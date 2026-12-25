using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Client;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Torf (<see cref="Peat"/>). PeatLook: ein Lager in der erzeugten Landschaft von oben, vom Boden, aus der Ferne und im Stich, eines im Sumpf, Stechen,
/// Torfstücke am Boden und in der Hand. PeatFire: Feuerstelle und Räucherpfanne mit Torf, Symbol und Lexikon.
/// </summary>
public partial class Probe
{
    private async Task PeatLook(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        server.SetSatietyForTest("Probe", 1400);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        var home = s.Player.WorldPosition;
        var land = server.Generator;
        int hx = (int)home.X, hz = (int)home.Z;
        int Ground(int x, int z) => land.FinishedGroundAt(x, z).Height;
        ushort Block(BlockPos p) => s.Client.World.GetBlock(p);
        async Task GoTo(Vec3d at, BlockPos there, string what)
        {
            s.Client.SendChat(FormattableString.Invariant($"/tp {at.X:0.0} {at.Y:0.0} {at.Z:0.0}"));
            await Until(() => (s.Player.WorldPosition - at).Length < 4, 10, "versetzt: " + what);
            await Until(() => new[] { -40, 0, 40 }.All(dx => new[] { -40, 0, 40 }.All(dz => s.Client.World.IsLoaded(there.X + dx, there.Y, there.Z + dz))), 60, "Gelände geladen: " + what);
            await Seconds(3);
            if (s.Client.IsDead) throw new Exception(what + ": der Spieler ist tot"); // sonst nimmt der Server danach nichts mehr an
        }
        // Ausguck: ein Granitblock in der Luft, danach wieder weg
        async Task Perch(Vec3d at, Vec3d to, string shot, double wait = 2)
        {
            var stone = new BlockPos((int)Math.Floor(at.X), (int)Math.Floor(at.Y) - 1, (int)Math.Floor(at.Z));
            if ((s.Player.WorldPosition - at).Length > 40) await ReachPlace(s, at); // sonst holt der Server den Spieler zurück
            server.SetBlocks((stone, BlockIds.Granite));
            await Until(() => Block(stone) == BlockIds.Granite, 5, "Ausguck: " + shot);
            LookFrom(s, at, to);
            await Seconds(wait);
            Shot(shot);
            server.SetBlocks((stone, BlockIds.Air));
        }
        // so viel Torf liegt offen im Umkreis, gezählt in der Welt, die der Spieler hat
        (int Bare, int Grown, int Below) Count(PeatBed b)
        {
            int bare = 0, grown = 0, below = 0;
            for (int x = -24; x <= 24; x++)
            for (int z = -24; z <= 24; z++)
            {
                var top = new BlockPos(b.X + x, Ground(b.X + x, b.Z + z), b.Z + z);
                if (Block(top) == BlockIds.Peat) bare++;
                if (Block(top) == BlockIds.SparsePeat) grown++;
                for (int d = 1; d < 4; d++) if (Block(top.Offset(0, -d, 0)) == BlockIds.Peat) below++;
            }
            return (bare, grown, below);
        }

        // ---------------- Lager auf der Wiese ----------------
        var near = land.PeatBedsNear(hx, hz, 700).ToList();
        int Trees(PeatBed b) => land.TreesIn(b.X - 20, b.Z - 20, b.X + 20, b.Z + 20).Count();
        // weit genug weg, damit die Probewelt dort noch keine alten Chunks hat
        var bed = near.Where(b => Math.Abs(b.X - hx) + Math.Abs(b.Z - hz) > 120 && !land.IsSwamp(b.X, b.Z, b.Y) && Trees(b) == 0 && Enumerable.Range(-3, 7).All(i => Math.Abs(Ground(b.X + i * 6, b.Z + 14) - b.Y) < 6))
            .OrderByDescending(b => b.Radius).First();
        int g = Ground(bed.X, bed.Z);
        s.Hud.Visible = false;
        await GoTo(new Vec3d(bed.X + 0.5, Ground(bed.X, bed.Z + 22) + 1.2, bed.Z + 22.5), new BlockPos(bed.X, g, bed.Z), "Lager auf der Wiese");
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 80);
        var seen = Count(bed);
        Note($"Lager bei {bed.X}|{g}|{bed.Z}, {Math.Sqrt(Math.Pow(bed.X - hx, 2) + Math.Pow(bed.Z - hz, 2)):0} Blöcke vom Start, Halbmesser {bed.Radius:0.0}: {seen.Bare} kahl, {seen.Grown} bewachsen, {seen.Below} darunter; {near.Count} Lager bis 700 Blöcke");
        if (seen.Bare + seen.Grown < 100) Fail("in der Welt liegt zu wenig Torf");
        await Perch(new Vec3d(bed.X + 2.5, g + 17, bed.Z + 13.5), new Vec3d(bed.X, g, bed.Z - 1), "torf_01_lager_von_oben");
        LookFrom(s, new Vec3d(bed.X + 0.5, Ground(bed.X, bed.Z + 17) + 1, bed.Z + 17.5), new Vec3d(bed.X, g + 0.5, bed.Z));
        await Seconds(1.5);
        Shot("torf_02_lager_vom_boden");
        int edge = Ground(bed.X + 2, bed.Z + 3);
        LookFrom(s, new Vec3d(bed.X + 2.5, edge + 1, bed.Z + 3.5), new Vec3d(bed.X + 0.5, g + 0.6, bed.Z - 1));
        await Seconds(1);
        Shot("torf_03_boden_nah");

        // ---------------- Stich ----------------
        var pit = new List<(BlockPos, ushort)>();
        for (int x = -2; x <= 2; x++)
        for (int z = 1; z <= 5; z++)
        for (int y = -4; y <= 6; y++) pit.Add((new BlockPos(bed.X + x, g + y, bed.Z + z), y == -4 ? BlockIds.Dirt : BlockIds.Air));
        server.SetBlocks([.. pit]);
        await Until(() => Block(pit[^1].Item1) == BlockIds.Air && Block(new BlockPos(bed.X, g - 1, bed.Z + 3)) == BlockIds.Air, 5, "Stich ausgehoben");
        LookFrom(s, new Vec3d(bed.X + 1.1, g - 3, bed.Z + 4.6), new Vec3d(bed.X - 0.2, g - 0.6, bed.Z + 1));
        await Seconds(1.2);
        Shot("torf_04_stich");
        await HandTo(s, 0, new ItemStack(Metals.Tool(Metal.Copper, MetalTool.Shovel), 1));
        s.Hud.Visible = true;
        var face = Enumerable.Range(0, 3).Select(d => new BlockPos(bed.X, g - d, bed.Z)).First(p => Block(p) == BlockIds.Peat);
        LookFrom(s, new Vec3d(bed.X + 0.5, g - 3, bed.Z + 3.2), face.Center);
        await Seconds(1);
        Note("Blickziel: " + s.Hud.LookAtText);
        if (!s.Hud.LookAtText.Contains("Torf")) Fail("im Blick ist kein Torf: " + s.Hud.LookAtText);
        Shot("torf_05_mit_schaufel");
        int loose = server.LooseItemCount(ItemIds.PeatPiece), had = s.Client.Inventory.CountOf(ItemIds.PeatPiece);
        s.Client.RequestBreak(face);
        await Until(() => Block(face) == BlockIds.Air, 4, "gestochen");
        await Until(() => server.LooseItemCount(ItemIds.PeatPiece) > loose || s.Client.Inventory.CountOf(ItemIds.PeatPiece) > had, 4, "Torfstücke fallen heraus");
        await Seconds(1.5);
        int got = s.Client.Inventory.CountOf(ItemIds.PeatPiece) - had;
        Note($"Gestochen: {got} Torfstücke aufgelesen, {server.LooseItemCount(ItemIds.PeatPiece)} liegen noch");

        // ---------------- Am Boden und in der Hand ----------------
        s.Hud.Visible = false;
        server.ClearInventoryForTest("Probe");
        // auf der anderen Seite des Lagers, damit der Spieler sie nicht aufliest
        var spot = new BlockPos(bed.X + 1, Ground(bed.X + 1, bed.Z - 6) + 1, bed.Z - 6);
        LookFrom(s, new Vec3d(spot.X + 0.5, Ground(spot.X, spot.Z + 3) + 1, spot.Z + 3.1), spot.Center);
        await Seconds(0.5);
        for (int i = 0; i < 3; i++) server.DropItemForTest(new Vec3d(spot.X + 0.1 + i * 0.5, spot.Y + 0.6, spot.Z + 0.3 + i % 2 * 0.4), new ItemStack(ItemIds.PeatPiece, 1 + i * 3));
        await Seconds(1.5);
        Shot("torf_06_stuecke_liegen");
        await HandTo(s, 0, new ItemStack(ItemIds.PeatPiece, 12));
        LookFrom(s, new Vec3d(bed.X + 0.5, Ground(bed.X, bed.Z + 12) + 1, bed.Z + 12.5), new Vec3d(bed.X, g + 1.5, bed.Z));
        await Seconds(1);
        Shot("torf_07_stueck_in_der_hand");
        server.ClearInventoryForTest("Probe");

        // ---------------- Fern: dasselbe Lager als Fernland ----------------
        await Perch(new Vec3d(bed.X + 0.5, g + 60, bed.Z - 60.5), new Vec3d(bed.X, g, bed.Z), "torf_08_aus_85_bloecken", 3);
        double wish = GameSettings.Options[GameOptions.FarLand];
        GameSettings.Set(GameOptions.FarLand, 1024);
        // hinter der Sichtweite, aber unter der Decke der Welt: Darüber hält kein Stein, und der Spieler stürzt ab
        var away = new Vec3d(bed.X + 0.5, Math.Min(g + 135, WorldConstants.WorldHeight - 8), bed.Z - 350.5);
        await ReachFar(s, away);
        LookFrom(s, away, new Vec3d(bed.X, g, bed.Z));
        await Seconds(0.8);
        Note($"Fernland: Sichtweite {s.Client.ViewDistance} Chunks, Fernsicht {s.FarLand.Distance}, Lager {(away - new Vec3d(bed.X, g, bed.Z)).Length:0} Blöcke weit, geladen: {s.Client.World.IsLoaded(bed.X, g, bed.Z)}");
        Shot("torf_09_fernland");
        GameSettings.Set(GameOptions.FarLand, wish);
        s.Client.SendChat("/heilen");

        // ---------------- Lager im Sumpf ----------------
        if (near.Where(b => land.IsSwamp(b.X, b.Z, b.Y)).OrderByDescending(b => b.Radius).Cast<PeatBed?>().FirstOrDefault() is { } moor)
        {
            int m = Ground(moor.X, moor.Z);
            await GoTo(new Vec3d(moor.X + 0.5, m + 1.2, moor.Z + 0.5), new BlockPos(moor.X, m, moor.Z), "Lager im Sumpf");
            server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 80);
            var wet = Count(moor);
            Note($"Lager im Sumpf bei {moor.X}|{m}|{moor.Z}: {wet.Bare} kahl, {wet.Grown} bewachsen, {wet.Below} darunter");
            await Perch(new Vec3d(moor.X + 4.5, m + 12, moor.Z + 20.5), new Vec3d(moor.X, m, moor.Z), "torf_10_im_sumpf");
        }
        else Note("kein Lager im Sumpf bis 700 Blöcke");
        await GoTo(home, home.ToBlockPos(), "wieder zu Hause");
    }

    /// <summary>Feuerstelle und Räucherpfanne mit Torf, dazu Symbol und Lexikon.</summary>
    private async Task PeatFire(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        s.Hud.Visible = false;
        server.ClearInventoryForTest("Probe");
        server.SetSatietyForTest("Probe", 1400);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        ushort Block(BlockPos p) => s.Client.World.GetBlock(p);

        // ---------------- Feuerstelle und Räucherpfanne ----------------
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(side, up, -ahead);
        var stage = new List<(BlockPos, ushort)>();
        for (int a = 0; a <= 5; a++)
        for (int sd = -3; sd <= 3; sd++)
        {
            stage.Add((At(a, sd, -1), BlockIds.Granite));
            for (int up = 0; up <= 4; up++) stage.Add((At(a, sd, up), BlockIds.Air));
        }
        BlockPos peatFire = At(3, -1), woodFire = At(3, 1), pan = At(4, 0);
        stage.AddRange([(peatFire, BlockIds.Campfire), (woodFire, BlockIds.Campfire), (pan, BlockIds.SmokePan)]);
        server.SetBlocks([.. stage]);
        await Until(() => Block(woodFire) == BlockIds.Campfire && Block(pan) == BlockIds.SmokePan, 5, "zwei Feuerstellen und die Pfanne stehen");
        server.PutInContainerForTest(peatFire, ContainerRules.FuelSlot, new ItemStack(ItemIds.PeatPiece, 8));
        server.PutInContainerForTest(woodFire, ContainerRules.FuelSlot, new ItemStack(ItemIds.Firewood, 8));
        foreach (var f in new[] { peatFire, woodFire }) server.PutInContainerForTest(f, ContainerRules.InputSlot, new ItemStack(ItemIds.Lime, 2));
        await HandTo(s, 0, new ItemStack(ItemIds.PeatPiece, 8));
        LookFrom(s, new Vec3d(feet.X + 0.5, feet.Y, feet.Z - 1.9), pan.Center + new Vec3d(0, -0.4, 0));
        await Seconds(0.4);
        s.Client.UseBlock(pan, sneak: true);
        await Seconds(0.8);
        int inPan = server.SmokeForTest(pan)?.Slots[0] is { Id: ItemIds.PeatPiece, Count: var n } ? n : 0;
        Note($"{inPan} Torfstücke in der Pfanne");
        if (inPan != 8) Fail("in die Räucherpfanne passen acht Torfstücke");
        Shot("torf_11_raeucherpfanne");
        server.LightForTest(peatFire);
        server.LightForTest(woodFire);
        await Until(() => Block(peatFire) == BlockIds.CampfireLit && Block(woodFire) == BlockIds.CampfireLit, 5, "beide Feuer brennen");
        LookFrom(s, new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.6), new Vec3d(feet.X + 0.5, feet.Y + 0.4, feet.Z - 2.5));
        await Seconds(1.5);
        Shot("torf_12_feuer_torf_links_holz_rechts");
        s.Hud.Visible = true;
        s.Client.UseBlock(peatFire);
        await Until(() => s.Client.Container?.Kind == ContainerKind.Campfire, 3, "Feuerstelle offen");
        await Seconds(1);
        Shot("torf_13_feuerstelle_offen");
        s.SetInventoryOpen(false);
        await Until(() => server.ContainerSlotsForTest(peatFire)[ContainerRules.OutputSlot].Id == ItemIds.Quicklime, 170, "Branntkalk über Torf");
        if (!server.ContainerSlotsForTest(woodFire)[ContainerRules.OutputSlot].IsEmpty) Fail("über Feuerholz darf aus Kalk nichts werden");
        Note("Kalk: über Torf Branntkalk, über Feuerholz nichts");

        // ---------------- Symbol und Lexikon ----------------
        server.ClearInventoryForTest("Probe");
        ushort[] row = [ItemIds.PeatPiece, ItemIds.Firewood, BlockIds.Dirt, ItemIds.ClayBall, ItemIds.Lignite, ItemIds.Charcoal];
        for (int i = 0; i < row.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(row[i], 4));
        await Until(() => Enumerable.Range(0, row.Length).All(i => s.Client.Inventory[i].Id == row[i]), 3, "Vergleichsreihe im Gepäck");
        s.SetInventoryOpen(true);
        await Seconds(0.8);
        Shot("torf_14_symbol");
        s.SetInventoryOpen(false);
        foreach (string page in new[] { $"item:{ItemIds.PeatPiece}", "guide:landschaften" })
        {
            s.OpenLexicon(page);
            await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == page, 3, "Lexikon: " + page);
            await Seconds(0.6);
            if (s.LexiconScreen.Overflow() is { } over) Fail("Lexikon: " + over);
            Shot("torf_15_lexikon_" + page.Split(':')[0]);
            for (int i = 0; i < 3 && s.LexiconScreen.ScrollForProbe(560); i++)
            {
                await Seconds(0.3);
                Shot($"torf_15_lexikon_{page.Split(':')[0]}_{i + 2}");
            }
            s.CloseLexicon();
            await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon zu");
        }
        server.ClearInventoryForTest("Probe");
        server.SetBlocks([.. stage.Where(p => p.Item1 == peatFire || p.Item1 == woodFire || p.Item1 == pan).Select(p => (p.Item1, BlockIds.Air)).Distinct()]);
        await Seconds(0.5);
    }
}
