using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Game.Audio;

namespace Selfcraft.Game;

/// <summary>
/// Woraus der Arbeitsspeicher besteht, nach jeder Stufe (Menü, Klänge, Bilder der Gegenstände, Welt, wieder Menü): .NET, Haufen von Godot und Treiber, große
/// Blöcke, Programmdateien; dazu die größten statischen Felder. <c>StartTime</c>: Startzeit. <c>WindowOpening</c>: das längste Bild beim ersten Öffnen der Fenster.
/// </summary>
public partial class Probe
{
    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryRegion
    {
        public nint Base, Allocation;
        public uint AllocationProtect;
        public ushort Partition;
        public nint Size;
        public uint State, Protect, Type;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct HeapTotals
    {
        public uint Size;
        public nint Allocated, Committed, Reserved, MaxReserve;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PageState
    {
        public nint Address, Flags;
    }

    [DllImport("kernel32.dll")] private static extern nint VirtualQuery(nint address, out MemoryRegion region, nint size);
    [DllImport("kernel32.dll")] private static extern uint GetProcessHeaps(uint count, [Out] nint[] heaps);
    [DllImport("kernel32.dll")] private static extern bool HeapSummary(nint heap, uint flags, ref HeapTotals totals);
    [DllImport("kernel32.dll")] private static extern bool K32QueryWorkingSetEx(nint process, [In, Out] PageState[] pages, int size);

    private async Task MemoryParts()
    {
        string folder = Path.Combine(Main.SavesDirectory, "speicher");
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
        await Until(() => _main.Menu!.Scene.IsShown, 20, "die Kulisse steht");
        Note($"Aufräumen vor dem Bild des Menüs: {_main.Menu!.Scene.SweepMilliseconds:0} ms");
        TellParts("Menü");
        await Until(() => SoundBank.Report.Seconds > 0, 60, "alle Klänge bereit");
        TellParts("Klänge bereit");
        await Task.Run(Selfcraft.Core.Meshing.BodyIcons.Prepare);
        TellParts("Bilder der Gegenstände gezeichnet");
        for (int visit = 1; visit <= 2; visit++)
        {
            _main.StartLocal("speicher", "Speicher", 20261438, "Probe");
            await Until(() => _main.Session!.Loaded, 60, "die Welt ist geladen");
            await Seconds(8);
            if (visit == 2) await OpenEverything();
            var (full, shared) = _main.Session!.Server!.SharedForTest(_main.Session.Client.World);
            Note($"   Blockfelder des Spiels: {full}, davon {shared} gemeinsam mit dem eigenen Server ({shared / 16.0:0} MB gespart)");
            Prove(shared > full / 2, $"die eigene Welt teilt ihre Blöcke: {shared} von {full}");
            var (count, waited, held) = World.MeshBuffers.ForProbe;
            Note($"   Netze: {count} umgefüllt, im Mittel {waited:0.00} ms auf einen der {World.MeshBuffers.AtOnce} Plätze gewartet, ihn {held:0.00} ms gehalten");
            TellParts($"Besuch {visit}, in der Welt");
            LeaveForMenu();
            await Until(() => _main.Menu!.Scene.IsShown, 20, "die Kulisse steht nach der Rückkehr");
            await Seconds(8);
            Note($"Aufräumen vor dem Bild des Menüs: {_main.Menu!.Scene.SweepMilliseconds:0} ms");
            TellParts($"Besuch {visit}, zurück im Menü");
        }
        Directory.Delete(folder, true);
        TrimCopies();
    }

    /// <summary>Der Übersetzungsspeicher der Grafikkarte, an eigenen Dateien nachgestellt: Nur der zu große verschwindet, und bis dahin kann ihn niemand füllen.</summary>
    private void TrimCopies()
    {
        string folder = Path.Combine(Main.SavesDirectory, "vulkan");
        Directory.CreateDirectory(folder);
        string big = Path.Combine(folder, "pipelines.probe.gross.cache"), small = Path.Combine(folder, "pipelines.probe.klein.cache");
        using (var file = File.Create(big)) file.SetLength(PipelineCache.Most + 1);
        File.WriteAllBytes(small, new byte[1000]);
        int count = PipelineCache.Trim(folder);
        using (var write = Godot.FileAccess.Open(big, Godot.FileAccess.ModeFlags.Write)) Prove(count == 1 && write is null, "der zu große Übersetzungsspeicher ist gesperrt");
        PipelineCache.EndForProbe();
        Prove(!File.Exists(big) && new FileInfo(small).Length == 1000, "danach ist er weg, der kleine bleibt");
        Directory.Delete(folder, true);
    }

    private void Prove(bool ok, string what)
    {
        if (ok) Note("   " + what);
        else Fail(what);
    }

    private void TellParts(string when)
    {
        const double mega = 1048576;
        using (var own = Process.GetCurrentProcess()) // so, wie der Spieler es im Aufgabenmanager sieht: ehe HoldNow alles aufräumt
            Note($"== {when}: ohne Aufräumen {own.PrivateMemorySize64 / mega:0} MB, belegt {own.WorkingSet64 / mega:0}, .NET angefordert {GC.GetGCMemoryInfo().TotalCommittedBytes / mega:0}");
        var now = HoldNow();
        var gc = GC.GetGCMemoryInfo(GCKind.Any);
        Note($"   aufgeräumt: Prozess {now.Private:0} MB, belegt {now.Working:0}; .NET {now.Heap:0} (angefordert {now.Committed:0}, Lücken {gc.FragmentedBytes / mega:0}), Godot {now.Engine:0}, "
            + $"Grafik {now.Video:0} (Texturen {Performance.GetMonitor(Performance.Monitor.RenderTextureMemUsed) / mega:0}, Puffer {Performance.GetMonitor(Performance.Monitor.RenderBufferMemUsed) / mega:0})");
        Note("   .NET je Generation (0, 1, 2, große, gepinnte): " + string.Join(", ", gc.GenerationInfo.ToArray().Select(g => $"{g.SizeAfterBytes / mega:0}")));

        var sums = new Dictionary<string, (long Committed, long Resident)>();
        var blocks = new Dictionary<nint, long>();
        nint probe = GCHandle.ToIntPtr(GCHandle.Alloc(now)), query = Marshal.SizeOf<MemoryRegion>();
        GCHandle.FromIntPtr(probe).Free();
        // Alles, was .NET verwaltet, liegt in derselben Reservierung wie ein festgehaltenes Feld
        var pinned = GCHandle.Alloc(GC.AllocateUninitializedArray<byte>(200000), GCHandleType.Pinned);
        VirtualQuery(pinned.AddrOfPinnedObject(), out var managed, query);
        pinned.Free();
        for (nint at = 0x10000; VirtualQuery(at, out var r, query) != 0 && r.Size > 0; at = r.Base + r.Size)
        {
            if (r.State != 0x1000) continue;
            string kind = r.Type == 0x1000000 ? "Programmdateien" : r.Type == 0x40000 ? "eingeblendete Dateien und geteilter Speicher"
                : r.Allocation == managed.Allocation ? ".NET-Haufen" : (r.Protect & 0x400) != 0 ? "Treiber, direkt beschrieben" : (r.Protect & 0xF0) != 0 ? "übersetzter Code" : "übriges Privates";
            if (kind == "übriges Privates") blocks[r.Allocation] = blocks.GetValueOrDefault(r.Allocation) + r.Size;
            long resident = 0;
            for (long done = 0, pages = r.Size / 4096; done < pages; done += 65536)
            {
                var part = new PageState[Math.Min(65536, pages - done)];
                for (int i = 0; i < part.Length; i++) part[i].Address = r.Base + (nint)((done + i) * 4096);
                K32QueryWorkingSetEx(-1, part, part.Length * 16);
                resident += part.Count(p => (p.Flags & 1) != 0) * 4096L;
            }
            var (c, w) = sums.GetValueOrDefault(kind);
            sums[kind] = (c + r.Size, w + resident);
        }
        foreach (var (kind, (committed, resident)) in sums.OrderByDescending(e => e.Value.Committed)) Note($"   {kind}: {committed / mega:0} MB, belegt {resident / mega:0}");
        var heaps = new nint[256];
        int count = (int)Math.Min(GetProcessHeaps(256, heaps), 256);
        long used = 0, held = 0;
        for (int i = 0; i < count; i++)
        {
            var t = new HeapTotals { Size = (uint)Marshal.SizeOf<HeapTotals>() };
            if (HeapSummary(heaps[i], 0, ref t)) (used, held) = (used + t.Allocated, held + t.Committed);
        }
        Note($"   Haufen von Windows ({count}): vergeben {used / mega:0} MB, angefordert {held / mega:0}");
        foreach (var size in blocks.Values.GroupBy(b => b switch { < 65536 => "unter 64 kB", < 1048576 => "bis 1 MB", < 4 * 1048576 => "1 bis 4 MB", < 16 * 1048576 => "4 bis 16 MB", < 64 * 1048576 => "16 bis 64 MB", _ => "ab 64 MB" }).OrderBy(g => g.Max()))
            Note($"     Privates {size.Key}: {size.Count()} Blöcke, {size.Sum() / mega:0} MB");
        Note("     die größten: " + string.Join(", ", blocks.Values.OrderDescending().Take(12).Select(b => $"{b / mega:0}")));
        var statics = StaticSizes();
        Note($"   statische Felder {statics.Values.Sum() / mega:0} MB: " + string.Join(", ", statics.OrderByDescending(e => e.Value).Take(25).Select(e => $"{e.Key} {e.Value / mega:0.0}")));
        Note($"   Klänge {SoundBank.HeldBytes / mega:0} MB");
    }

    /// <summary>Startzeit allein: bis die Kulisse steht und bis alle Klänge bereit sind, dazu die Rechenzeit, die auch auf einem vollen Rechner vergleichbar bleibt.</summary>
    private async Task StartTime()
    {
        void Tell(string when)
        {
            using var own = Process.GetCurrentProcess();
            Note($"{when}: {(DateTime.Now - own.StartTime).TotalSeconds:0.00} s nach dem Start, Rechenzeit {own.TotalProcessorTime.TotalSeconds:0.00} s");
        }
        Tell("Erster Schritt");
        await Until(() => _main.Menu!.Scene.IsShown, 30, "die Kulisse steht");
        Tell("Kulisse steht");
        Note($"Kulisse: {_main.Menu!.Scene.LoadSeconds:0.00} s nach dem Öffnen des Menüs, dazu {_main.Menu!.Scene.SweepMilliseconds:0} ms Aufräumen");
        await Until(() => SoundBank.Report.Seconds > 0, 60, "alle Klänge bereit");
        Tell("Klänge bereit");
    }

    /// <summary>Startzeit, Laden einer neuen Welt und je Fenster das längste Bild beim ersten und zweiten Öffnen, ohne Warten auf den Bildschirm.</summary>
    private async Task WindowOpening()
    {
        using (var own = Process.GetCurrentProcess()) Note($"Bis zu diesem Schritt (Menü und rund 1 s Warten) {(DateTime.Now - own.StartTime).TotalSeconds:0.00} s, Kulisse nach {_main.Menu!.Scene.LoadSeconds:0.00} s");
        string folder = Path.Combine(Main.SavesDirectory, "fenster");
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
        var watch = Stopwatch.StartNew();
        _main.StartLocal("fenster", "Fenster", 20261438, "Probe");
        await Until(() => _main.Session!.Loaded, 60, "die Welt ist geladen");
        Note($"Welt geladen nach {watch.Elapsed.TotalSeconds:0.00} s");
        var s = _main.Session!;
        var sync = DisplayServer.WindowGetVsyncMode();
        int limit = Engine.MaxFps;
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        await Seconds(1);

        async Task<double> Longest(Action act, int frames = 8)
        {
            ulong last = Time.GetTicksUsec(), worst = 0;
            act();
            for (int i = 0; i < frames; i++)
            {
                await Frame();
                ulong now = Time.GetTicksUsec();
                (worst, last) = (Math.Max(worst, now - last), now);
            }
            return worst / 1000.0;
        }

        // gleich nach dem Laden, während der Hintergrund noch zeichnet: So ungünstig trifft es ein Spieler
        for (int round = 1; round <= 3; round++)
        {
            double calm = await Longest(() => { }, 60);
            double bag = await Longest(() => s.SetInventoryOpen(true));
            var pages = new List<double>();
            for (int i = 0; i < 12; i++) pages.Add(await Longest(() => s.InventoryScreen.PageForProbe(1)));
            for (int i = 0; i < 12; i++) s.InventoryScreen.PageForProbe(-1);
            s.SetInventoryOpen(false);
            await Seconds(0.3);
            s.Server!.RunCommand("gamemode kreativ Probe");
            await Until(() => s.Client.Creative, 5, "Kreativmodus");
            double creative = await Longest(() => s.SetInventoryOpen(true));
            var all = new List<double>();
            for (int i = 0; i < 12; i++) all.Add(await Longest(() => s.InventoryScreen.PageForProbe(1)));
            for (int i = 0; i < 12; i++) s.InventoryScreen.PageForProbe(-1);
            s.SetInventoryOpen(false);
            s.Server!.RunCommand("gamemode ueberleben Probe");
            await Until(() => !s.Client.Creative, 5, "wieder Überleben");
            double book = await Longest(() => s.OpenLexicon(null));
            var things = new List<double>();
            foreach (ushort id in (ushort[])[Core.Items.ItemIds.FlintAxe, Core.World.BlockIds.Torch, Core.World.BlockIds.Sawmill, Core.Items.ItemIds.BucketHoney]) things.Add(await Longest(() => s.LexiconScreen.ShowPage(Core.Help.Lexicon.ItemPageId(id)), 20));
            s.CloseLexicon();
            Note($"Runde {round}: ruhig {calm:0.0} ms | Rucksack {bag:0.0} | Liste blättern im Mittel {pages.Average():0.0}, höchstens {pages.Max():0.0} | Kreativliste {creative:0.0}, blättern {all.Average():0.0}, höchstens {all.Max():0.0} | "
                + $"Lexikon {book:0.0}, Gegenstandsseiten {things.Average():0.0}, höchstens {things.Max():0.0}");
            await Seconds(round == 1 ? 25 : 1); // danach ist der Hintergrund fertig
        }
        DisplayServer.WindowSetVsyncMode(sync);
        Engine.MaxFps = limit;
        LeaveForMenu();
        await Until(() => _main.Menu!.Scene.IsShown, 20, "die Kulisse steht nach der Rückkehr");
        Directory.Delete(folder, true);
    }
}
