using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Bronzezeit: Schöpfrad mit Holzrinne am Feld und Pochwerk, beide an der Welle eines kleinen Wasserrads. Fotos aus der Nähe, von der Seite und zu
/// mehreren Zeitpunkten; dazu wird gemessen, dass sich alles im Takt der Welle bewegt und mit ihr stehen bleibt.
/// </summary>
public partial class Probe
{
    /// <summary>Wo das Wasserrad des Hofs steht (Nabe); null, solange er nicht gebaut ist.</summary>
    private BlockPos? _worksYard;

    /// <summary>
    /// Der Hof: Das Wasserrad dreht in einem Graben, der nach Süden läuft. Nach Osten treibt seine Welle das Schöpfrad über einem Teich; das gießt
    /// in eine Rinne, die eine Stufe hinab an einem Feld entlangläuft. Nach Westen treibt sie das Pochwerk mit dem Trog nach Süden.
    /// </summary>
    private async Task<(BlockPos Wheel, BlockPos Scoop, BlockPos Mill, BlockPos[] Flumes)> WorksYard(GameSession s)
    {
        var server = s.Server!;
        bool fresh = _worksYard is null;
        var wheel = _worksYard ??= s.Player.WorldPosition.ToBlockPos().Offset(0, 0, -7);
        var scoop = wheel.Offset(3, 0, 0);
        var mill = wheel.Offset(-3, 0, 0);
        BlockPos[] flumes = [wheel.Offset(4, 1, 0), wheel.Offset(5, 1, 0), wheel.Offset(6, 1, 0), wheel.Offset(7, 1, 0),
            wheel.Offset(7, 0, 0), .. Enumerable.Range(1, 5).Select(i => wheel.Offset(7, 0, i))];
        if (!fresh) return (wheel, scoop, mill, flumes);

        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        server.SetSatietyForTest("Probe", 1400);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 10");
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
        ushort dirt = Soil.Dirt(Soil.DefaultTier);
        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -11; x <= 14; x++)
        for (int z = -9; z <= 12; z++)
        {
            for (int y = -4; y <= -2; y++) b[wheel.Offset(x, y, z)] = dirt;
            b[wheel.Offset(x, -1, z)] = Soil.Grass(2);
            for (int y = 0; y <= 9; y++) b[wheel.Offset(x, y, z)] = BlockIds.Air;
        }
        for (int z = -5; z <= 3; z++) b[wheel.Offset(0, -1, z)] = BlockIds.Air; // Mühlgraben
        for (int x = 2; x <= 3; x++)
        for (int z = -3; z <= 3; z++) // Teich, in der Mitte zwei tief
        {
            b[wheel.Offset(x, -1, z)] = BlockIds.Water;
            if (Math.Abs(z) < 3) b[wheel.Offset(x, -2, z)] = BlockIds.Water;
        }
        for (int z = 1; z <= 5; z++)
            foreach (int x in (int[])[5, 6, 8, 9])
            {
                b[wheel.Offset(x, -1, z)] = Soil.Farmland(3);
                b[wheel.Offset(x, 0, z)] = (ushort)(BlockIds.Wheat0 + 2);
            }
        b[wheel] = BlockIds.WaterWheel; // Achse Ost–West
        foreach (int x in (int[])[-2, -1, 1, 2]) b[wheel.Offset(x, 0, 0)] = BlockIds.Axle;
        b[scoop] = Facings.Make(BlockIds.ScoopWheel, 1);
        b[mill] = BlockIds.StampMill; // Trog nach Süden
        b[mill.Offset(0, 1, 0)] = BlockIds.StampMillTop;
        foreach (var p in flumes) b[p] = BlockIds.Flume;
        b[wheel.Offset(5, 0, 0)] = BlockIds.Log; // Stütze unter der Rinne
        server.SetBlocks([.. b.Select(x => (x.Key, x.Value))]);
        await Until(() => Draft.IsScoop(s.Client.World.GetBlock(scoop)) && Draft.IsStampMill(s.Client.World.GetBlock(mill)), 10, "der Hof steht");
        s.Player.Teleport(Spot(wheel, 0, 0, 6));
        await Seconds(2);
        server.SetBlocks((wheel.Offset(0, -1, -5), BlockIds.Water));
        await Until(() => server.PowerAt(wheel).Supply > 0, 25, "das Wasser treibt das Rad");
        return (wheel, scoop, mill, flumes);
    }

    private static double Turned(float from, float to) => (to - from + MathF.PI * 4) % (MathF.PI * 4);

    private async Task ScoopWheel(GameSession s)
    {
        var server = s.Server!;
        var (wheel, scoop, _, flumes) = await WorksYard(s);
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);
        async Task Look(Vec3d from, Vec3d to, double wait = 0.7)
        {
            s.Player.Teleport(from);
            await Seconds(0.1);
            LookFrom(s, from, to);
            await Seconds(wait);
        }

        await Until(() => flumes.All(p => Draft.IsWetFlume(At(p))), 12, "alle Rinnen haben Wasser");
        var power = server.PowerAt(scoop);
        Note($"Kraft {power.Supply}, gebraucht {power.Demand}, {power.Ratio:P0}; Anzeige: {s.Client.WorksRate(scoop) * Draft.ScoopFlow:0.#} l/min");
        if (Math.Abs(s.Client.WorksRate(scoop) - power.Ratio) > 0.001) Fail("Die Anzeige passt nicht zur Kraft am Server");
        await Seconds(6);

        // Gleiches Tempo wie die Welle, und das Wasser läuft
        float a0 = s.RotorView.AngleAt(scoop) ?? 0, w0 = s.RotorView.AngleAt(wheel) ?? 0;
        int dips = s.PaddleSplashes;
        await Seconds(2);
        double turnedScoop = Turned(a0, s.RotorView.AngleAt(scoop) ?? 0), turnedWheel = Turned(w0, s.RotorView.AngleAt(wheel) ?? 0);
        Note($"In 2 s drehte das Schöpfrad {turnedScoop:0.00}, das Wasserrad {turnedWheel:0.00}; {s.PaddleSplashes - dips} Schaufeln und Töpfe tauchten; {s.Works.Drops} Stücke Wasser in der Luft");
        if (turnedScoop < 0.5 || Math.Abs(turnedScoop - turnedWheel) > 0.05) Fail("Das Schöpfrad dreht nicht mit der Welle");
        if (s.Works.Drops < 5) Fail("Aus den Töpfen läuft kein Wasser");

        await Look(Spot(scoop, 5.5, 1.2, 6.4), Spot(scoop, 0.8, 0.9, 0.5));
        Shot("werk_01_hof");
        await Look(Spot(scoop, 3.3, 1.1, 2.6), Spot(scoop, 0.4, 1.1, 0));
        for (int i = 0; i < 4; i++)
        {
            Shot($"werk_02_ausguss_{i}");
            await Seconds(0.22);
        }
        await Look(Spot(scoop, 2.1, 1.2, 1.1), Spot(scoop, 0.4, 1.35, 0));
        Shot("werk_03_ausguss_nah");
        await Look(Spot(scoop, 3.4, 0, -2.4), Spot(scoop, 0.2, 0.5, 0));
        Shot("werk_04_seite");
        await Look(Spot(scoop, 0.3, 0, 4.6), Spot(scoop, 0.3, 0.4, 0));
        Shot("werk_05_kante");
        await Look(Spot(scoop, -2.6, 1.4, -3.2), Spot(scoop, 0, 0.5, 0));
        Shot("werk_06_hinten");
        await Look(Spot(wheel, 9.6, 0.6, 8.2), Spot(wheel, 6.4, 0, 1.5));
        Shot("werk_07_feld");
        await Look(Spot(wheel, 8.4, 0.5, -1.6), Spot(wheel, 7, 0.4, 0.2));
        Shot("werk_08_gefaelle");
        await Look(Spot(scoop, 2.6, 0, 1.6), scoop.Center + new Vec3d(0, 0.05, 0), 0.9);
        Note("Blickziel Schöpfrad: " + s.Hud.LookAtText.Replace("\n", " / "));
        if (!s.Hud.LookAtText.Contains("l/min")) Fail("Beim Anschauen fehlt, was das Schöpfrad fördert");
        Shot("werk_09_blickziel");
        await Look(Spot(flumes[7], -1.2, 0, 1.2), flumes[7].Center + new Vec3d(0, -0.3, 0), 0.9);
        Note("Blickziel Rinne: " + s.Hud.LookAtText.Replace("\n", " / "));

        // Ohne Welle steht alles
        server.SetBlocks((wheel.Offset(2, 0, 0), BlockIds.Air));
        await Until(() => (s.RotorView.SpeedAt(scoop) ?? 1) == 0, 3, "das Schöpfrad steht");
        await Look(Spot(scoop, 3.3, 1.1, 2.6), Spot(scoop, 0.4, 1.1, 0), 1);
        a0 = s.RotorView.AngleAt(scoop) ?? 0;
        await Until(() => flumes.All(p => At(p) == BlockIds.Flume), 6, "die Rinnen fallen trocken");
        await Seconds(0.5);
        if (Turned(a0, s.RotorView.AngleAt(scoop) ?? 0) > 1e-4) Fail("Das Schöpfrad dreht ohne Welle");
        Note($"Ohne Welle: Winkel fest, {s.Works.Drops} Wasserflächen in den Töpfen");
        Shot("werk_10_steht");
        server.SetBlocks((wheel.Offset(2, 0, 0), BlockIds.Axle));

        // In der Hand
        foreach (var (item, name) in new[] { (BlockIds.ScoopWheel, "schoepfrad"), (BlockIds.Flume, "rinne") })
        {
            await HandTo(s, 0, new ItemStack(item, 1));
            await Look(Spot(wheel, 11, 0, 9), Spot(wheel, 6, 1.4, 3), 0.8);
            Shot($"werk_11_hand_{name}");
        }
        server.ClearInventoryForTest("Probe");
        await Until(() => flumes.All(p => Draft.IsWetFlume(At(p))), 12, "es läuft wieder");
    }

    private async Task Stamps(GameSession s)
    {
        var server = s.Server!;
        var (wheel, _, mill, _) = await WorksYard(s);
        async Task Look(Vec3d from, Vec3d to, double wait = 0.7)
        {
            s.Player.Teleport(from);
            await Seconds(0.1);
            LookFrom(s, from, to);
            await Seconds(wait);
        }

        // Leer: Die Stempel gehen, aber es staubt nicht
        await Until(() => (s.RotorView.SpeedAt(mill) ?? 0) > 0, 10, "die Welle dreht das Pochwerk");
        await Look(Spot(mill, 0.4, 0, 2.6), Spot(mill, 0, 0.8, 0));
        int fell = s.StampsFallen, crushed = s.StampsCrushing;
        var begin = DateTime.UtcNow;
        await Seconds(4);
        double rate = (s.StampsFallen - fell) / (DateTime.UtcNow - begin).TotalSeconds, want = StampMotion.StrikesPerSecond(s.RotorView.SpeedAt(mill) ?? 0);
        Note($"Leer: {rate:0.00} Schläge je Sekunde, nach der Welle {want:0.00}; davon auf Erz {s.StampsCrushing - crushed}");
        if (Math.Abs(rate - want) > 0.5) Fail("Die Stempel fallen nicht im Takt der Welle");
        if (s.StampsCrushing != crushed) Fail("Der leere Trog klingt und staubt wie ein voller");
        Note("Blickziel leer: " + s.Hud.LookAtText.Replace("\n", " / "));
        Shot("werk_20_leer");

        server.PutInContainerForTest(mill, ContainerRules.MachineInSlot, new ItemStack(CrystalOres.Of(0, Enum.GetValues<OreGrade>()[^1]), 40));
        await Until(() => s.Works.Lumps == StampMotion.Stamps, 4, "Brocken liegen im Trog");
        await Seconds(1.5);
        // Jeder Schlag fällt, wenn der Stempel unten ist
        var low = new List<float>();
        void Hit(BlockPos p, int stamp) => low.Add(StampMotion.Lift(s.RotorView.AngleAt(p) ?? 0, stamp));
        s.RotorView.StampFell += Hit;
        crushed = s.StampsCrushing;
        for (int i = 0; i < 6; i++)
        {
            Shot($"werk_21_stempel_{i}");
            await Seconds(0.17);
        }
        await Seconds(3);
        s.RotorView.StampFell -= Hit;
        Note($"{low.Count} Schläge, Stempel dabei höchstens {(low.Count > 0 ? low.Max() : -1):0.00} Pixel hoch, {s.StampsCrushing - crushed} auf Erz");
        if (low.Count < 3 || low.Max() > 0.6f) Fail("Der Klang trifft den Aufschlag nicht");
        if (s.StampsCrushing == crushed) Fail("Auf Erz klingt und staubt es nicht");
        Note("Blickziel: " + s.Hud.LookAtText.Replace("\n", " / "));
        if (!s.Hud.LookAtText.Contains("Schläge je Sekunde")) Fail("Beim Anschauen fehlt, was das Pochwerk tut");

        await Look(Spot(mill, 0.5, -0.3, 1.5), Spot(mill, 0, 0.4, 0.2));
        for (int i = 0; i < 3; i++)
        {
            Shot($"werk_22_trog_{i}");
            await Seconds(0.3);
        }
        await Look(Spot(mill, -2.6, 0.2, 0.9), Spot(mill, 0, 0.75, 0));
        Shot("werk_23_seite");
        await Look(Spot(mill, -0.9, -0.1, -1.7), Spot(mill, 0, 0.6, 0));
        for (int i = 0; i < 6; i++) // eine Nocke hebt, gleitet ab, der Stempel fällt
        {
            Shot($"werk_24_nocken_{i}");
            await Seconds(0.15);
        }
        await Look(Spot(wheel, -6.4, 1.2, 5.4), Spot(wheel, -0.5, 0.6, 0));
        Shot("werk_25_hof");

        await Until(() => server.ContainerSlotsForTest(mill)[ContainerRules.MachineOutSlot].Count > 0, 20, "das Pochwerk zerstößt Erz");
        await Look(Spot(mill, 0.4, 0, 2.2), Spot(mill, 0, 0.8, 0));
        s.Client.UseBlock(mill.Offset(0, 1, 0));
        await Until(() => s.Client.Container?.Kind == ContainerKind.StampMill, 3, "Fenster über die obere Hälfte offen");
        await Seconds(1.2);
        Note($"Fenster: {s.InventoryScreen.RecipeRowsShown} Zeilen, hervorgehoben {string.Join(", ", s.InventoryScreen.RecipeRowLit.Select(i => ItemRegistry.Get(i).Name))} · {s.Client.Container!.Info.Replace("\n", " / ")}");
        Shot("werk_26_fenster");
        s.SetInventoryOpen(false);
        await Seconds(0.4);

        // Ohne Welle steht alles, mitten im Hub
        server.SetBlocks((wheel.Offset(-1, 0, 0), BlockIds.Air));
        await Until(() => (s.RotorView.SpeedAt(mill) ?? 1) == 0, 3, "das Pochwerk steht");
        float angle = s.RotorView.AngleAt(mill) ?? 0;
        fell = s.StampsFallen;
        await Seconds(1.5);
        if (s.StampsFallen != fell || Turned(angle, s.RotorView.AngleAt(mill) ?? 0) > 1e-4) Fail("Ohne Welle fallen noch Stempel");
        Note("Blickziel ohne Welle: " + s.Hud.LookAtText.Replace("\n", " / "));
        Shot("werk_27_steht");
        server.SetBlocks((wheel.Offset(-1, 0, 0), BlockIds.Axle));
        await HandTo(s, 0, new ItemStack(BlockIds.StampMill, 1));
        await Look(Spot(wheel, -8, 0, 8), Spot(wheel, -4, 1.3, 3), 0.8);
        Shot("werk_28_hand");
        server.ClearInventoryForTest("Probe");

        s.OpenLexicon("guide:maschinen");
        await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:maschinen", 3, "Lexikon: Maschinen");
        foreach (string part in (string[])["Schöpfrad und Holzrinne", "Pochwerk"])
        {
            await Seconds(0.4);
            var heading = s.LexiconScreen.FindChildren("*", nameof(Godot.Label), true, false).OfType<Godot.Label>().LastOrDefault(l => l.Text == part && l.IsVisibleInTree());
            if (heading is null) { Fail("Im Lexikon fehlt der Abschnitt " + part); continue; }
            s.LexiconScreen.ScrollForProbe((int)heading.GlobalPosition.Y - 160);
            await Seconds(0.4);
            Shot("werk_29_lexikon_" + (part == "Pochwerk" ? "pochwerk" : "schoepfrad"));
        }
        if (s.LexiconScreen.Overflow() is { } over) Fail("Lexikon: " + over);
        s.CloseLexicon();
        await Seconds(0.3);
    }
}
