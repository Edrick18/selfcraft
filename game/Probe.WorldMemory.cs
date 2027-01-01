using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Godot;

namespace Selfcraft.Game;

/// <summary>
/// Oft in eine Welt und zurück ins Hauptmenü: Sitzung, Client, Server und Gelände müssen danach frei sein, und der Speicher darf nach dem
/// Einschwingen nicht weiter wachsen. Aufgeschlüsselt nach .NET, Godot, Grafik und dem ganzen Prozess.
/// </summary>
public partial class Probe
{
    private const int WorldVisits = 6, Settled = 3;
    private const string MeshPool = "MeshBuffers.Spare";

    private sealed record WorldHold(double Private, double Working, double Heap, double Committed, double Engine, double Video, double Objects, double Resources, int Threads, int Handles);

    private static WorldHold HoldNow()
    {
        for (int i = 0; i < 3; i++)
        {
            GC.Collect(2, GCCollectionMode.Aggressive, true, true);
            GC.WaitForPendingFinalizers();
        }
        const double mega = 1048576;
        using var p = Process.GetCurrentProcess();
        return new WorldHold(p.PrivateMemorySize64 / mega, p.WorkingSet64 / mega, GC.GetTotalMemory(false) / mega, GC.GetGCMemoryInfo().TotalCommittedBytes / mega,
            Performance.GetMonitor(Performance.Monitor.MemoryStatic) / mega, Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed) / mega,
            Performance.GetMonitor(Performance.Monitor.ObjectCount), Performance.GetMonitor(Performance.Monitor.ObjectResourceCount), p.Threads.Count, p.HandleCount);
    }

    /// <summary>Schwache Verweise auf alles Große einer Sitzung; eine eigene Methode, damit hier keine starken liegen bleiben.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private (string Name, WeakReference Ref)[] HoldRefs()
    {
        var s = _main.Session!;
        return [("Sitzung", new(s)), ("Client", new(s.Client)), ("Gelände des Clients", new(s.Client.World)), ("Server", new(s.Server))];
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void LeaveForMenu()
    {
        var s = _main.Session!;
        s.SetProcess(false); // sonst meldet die Sitzung im selben Bild noch „Verbindung verloren“ und öffnet ein zweites Menü
        s.Shutdown();
        _main.ShowMenu(null);
    }

    /// <summary>Jedes Fenster einmal auf und zu: Manche entstehen erst dabei.</summary>
    private async Task OpenEverything()
    {
        async Task Show(Action<GameSession> open, Action<GameSession> close)
        {
            open(_main.Session!);
            await Seconds(0.4);
            close(_main.Session!);
            await Seconds(0.1);
        }
        await Show(s => s.SetInventoryOpen(true), s => s.SetInventoryOpen(false));
        await Show(s => s.OpenLexicon(null), s => s.CloseLexicon());
        await Show(s => s.SetMapOpen(true), s => s.SetMapOpen(false));
        await Show(s => s.SetPaused(true), s => s.SetPaused(false));
    }

    /// <summary>
    /// Was von der verlassenen Welt noch im Speicher steht. Eine Hintergrundaufgabe darf nach dem Hinausgehen noch zu Ende rechnen und hält die Welt solange fest;
    /// danach muss sie frei sein.
    /// </summary>
    private async Task<string[]> StillHeld((string Name, WeakReference Ref)[] refs)
    {
        int waited = 0;
        for (; waited < 20 && refs.Any(r => r.Ref.IsAlive); waited++)
        {
            await Seconds(1);
            HoldNow();
        }
        if (waited > 0) Note($"  Die Welt war erst {waited} s später frei");
        return [.. refs.Where(r => r.Ref.IsAlive).Select(r => r.Name)];
    }

    private async Task WorldMemory()
    {
        string folder = Path.Combine(Main.SavesDirectory, "speicher");
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
        // Modelle und Bilder aller Gegenstände entstehen im Hintergrund und bleiben; ohne sie sähe das Füllen über mehrere Besuche wie ein Leck aus
        await Task.Run(Selfcraft.Core.Meshing.BodyIcons.Prepare);
        var held = new List<WorldHold> { HoldNow() };
        Tell(0, held[0]);
        for (int round = 1; round <= WorldVisits; round++)
        {
            _main.StartLocal("speicher", "Speicher", 20261438, "Probe");
            var refs = HoldRefs();
            await Until(() => _main.Session!.Loaded, 60, "die Welt ist geladen");
            await Seconds(2);
            if (round % 2 == 0) await OpenEverything();
            LeaveForMenu();
            await Until(() => _main.Menu!.Scene.IsShown, 20, "die Kulisse steht nach der Rückkehr");
            await Seconds(1.5);
            var now = HoldNow();
            held.Add(now);
            if (round == Settled) _staticSizes = StaticSizes();
            Tell(round, now);
            var alive = await StillHeld(refs);
            var lone = LoneNodes();
            if (lone.Count > 0) Fail($"Nach Besuch {round} Knoten ohne Eltern: {CountByType(lone)}");
            if (alive.Length == 0) continue;
            Fail($"Nach Besuch {round} noch im Speicher: {string.Join(", ", alive)}");
            ShowHolders([.. refs.Select(r => r.Ref.Target)]);
            break;
        }
        TellGrowth();
        // die ersten Besuche füllen Zwischenspeicher, die bleiben sollen; danach darf nichts mehr dazukommen
        if (held.Count == WorldVisits + 1)
        {
            var (settled, last) = (held[Settled], held[^1]);
            // Die Puffer der nahen Netze füllen sich über mehrere Besuche bis zu ihrer Zahl (WorldRenderer.MaxUrgentJobs); sie zählen für sich
            double pool = StaticSizes().GetValueOrDefault(MeshPool) / 1048576.0, before = _staticSizes!.GetValueOrDefault(MeshPool) / 1048576.0;
            Limit(".NET ohne den Vorrat der Netze", settled.Heap - before, last.Heap - pool, 20, "MB");
            if (pool > 300) Fail($"Der Vorrat der Netze belegt {pool:0} MB, erlaubt sind 300");
            Limit("Godot", settled.Engine, last.Engine, 10, "MB");
            Limit("Grafik", settled.Video, last.Video, 40, "MB");
            // Der angeforderte Speicher (Private) springt je Lauf zufällig um gut 300 MB hin und her; belegt wächst ohne Leck um 26 bis 74 MB, mit dem Leck vom 24.12.2026 waren es 1000
            Limit("Belegter Speicher", settled.Working, last.Working, 200, "MB");
            Limit("Objekte", settled.Objects, last.Objects, 200, "Stück");
        }
        Directory.Delete(folder, true);

        void Limit(string what, double from, double to, double most, string unit)
        {
            if (to - from > most) Fail($"{what} wächst von Besuch {Settled} bis {WorldVisits} um {to - from:0} {unit}, erlaubt sind {most:0}");
        }

        void Tell(int round, WorldHold h) => Note(
            $"Besuch {round}: Prozess {h.Private:0} MB (belegt {h.Working:0}), .NET {h.Heap:0} MB (angefordert {h.Committed:0}), Godot {h.Engine:0} MB, Grafik {h.Video:0} MB, " +
            $"{h.Objects:0} Objekte, {h.Resources:0} Ressourcen, {h.Threads} Fäden, {h.Handles} Griffe");
    }

    /// <summary>
    /// Knoten, die weder im Baum sind noch Eltern haben. Niemand gibt sie frei, und trägt einer ein eigenes Skript, hält er alles fest, was er kennt.
    /// Godot führt sein Verzeichnis der Knoten nicht öffentlich; fehlt es in einer neuen Fassung, meldet der Schritt das.
    /// </summary>
    private static List<Node> LoneNodes()
    {
        var list = new List<Node>();
        var known = typeof(GodotObject).Assembly.GetType("Godot.DisposablesTracker")?.GetProperty("GodotObjectInstances", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(null)
            as IEnumerable ?? throw new InvalidOperationException("Godots Verzeichnis der Knoten nicht gefunden");
        foreach (var entry in known)
            if (entry.GetType().GetProperty("Key")?.GetValue(entry) is WeakReference<GodotObject> weak && weak.TryGetTarget(out var o) && IsInstanceValid(o)
                && o is Node n && !n.IsInsideTree() && n.GetParent() is null && !n.IsQueuedForDeletion()) list.Add(n);
        return list;
    }

    private Dictionary<string, long>? _staticSizes;

    /// <summary>Welche statischen Felder seit dem Einschwingen gewachsen sind: Bei einem Wachstum ohne verlorene Sitzung liegt es in einem Zwischenspeicher.</summary>
    private void TellGrowth()
    {
        if (_staticSizes is not { } before) return;
        var now = StaticSizes();
        const double mega = 1048576;
        Note($"In statischen Feldern: {before.Values.Sum() / mega:0} MB nach Besuch {Settled}, {now.Values.Sum() / mega:0} MB jetzt");
        foreach (var (name, size) in now.OrderByDescending(e => e.Value - before.GetValueOrDefault(e.Key)).Take(12))
            Note($"  {name}: {before.GetValueOrDefault(name) / mega:0.0} → {size / mega:0.0} MB");
    }

    /// <summary>Ungefähre Größe dessen, was jedes statische Feld hält; was zwei erreichen, zählt beim ersten.</summary>
    private static Dictionary<string, long> StaticSizes()
    {
        var sizes = new Dictionary<string, long>();
        var fields = new Dictionary<Type, (FieldInfo[] Refs, int Bytes)>();
        var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
        var queue = new Queue<object>();
        void Look(object? o)
        {
            if (o is null or MemberInfo or Assembly or Module or WeakReference or System.Threading.Thread || o is not ValueType && !seen.Add(o)) return;
            queue.Enqueue(o);
        }
        foreach (var type in typeof(Main).Assembly.GetTypes().Concat(typeof(Selfcraft.Core.World.ChunkMap).Assembly.GetTypes()))
            if (!type.ContainsGenericParameters && !type.FullName!.Contains(nameof(Probe)))
                foreach (var f in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (f.IsLiteral || f.FieldType.IsPrimitive || f.FieldType.IsEnum || f.FieldType.IsPointer) continue;
                    Look(f.GetValue(null));
                    long size = 0;
                    while (queue.Count > 0)
                    {
                        var o = queue.Dequeue();
                        if (o is string text) size += 22 + text.Length * 2;
                        else if (o is Array array)
                        {
                            var e = o.GetType().GetElementType()!;
                            bool plain = Flat(e);
                            size += 24 + array.LongLength * (e.IsValueType ? SizeOf(e) : 8);
                            if (!plain) foreach (var one in array) Look(one);
                        }
                        else
                        {
                            var (refs, bytes) = Of(o.GetType());
                            if (o is not ValueType) size += 16 + bytes;
                            foreach (var r in refs) Look(r.GetValue(o));
                        }
                    }
                    if (size > 0) sizes[$"{type.Name}.{f.Name}"] = sizes.GetValueOrDefault($"{type.Name}.{f.Name}") + size;
                }
        return sizes;

        (FieldInfo[] Refs, int Bytes) Of(Type type)
        {
            if (fields.TryGetValue(type, out var known)) return known;
            var list = new List<FieldInfo>();
            int bytes = 0;
            for (var t = type; t is not null && t != typeof(object); t = t.BaseType)
                foreach (var f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    bytes += f.FieldType.IsValueType ? SizeOf(f.FieldType) : 8;
                    if (!Flat(f.FieldType)) list.Add(f);
                }
            return fields[type] = ([.. list], bytes);
        }

        bool Flat(Type t) => t.IsPrimitive || t.IsEnum || t.IsPointer || t.IsByRefLike || t.IsValueType && Of(t).Refs.Length == 0;

        int SizeOf(Type t) => t.IsEnum ? SizeOf(Enum.GetUnderlyingType(t)) : !t.IsPrimitive ? t.IsPointer || t.IsByRefLike ? 8 : Of(t).Bytes
            : t == typeof(byte) || t == typeof(sbyte) || t == typeof(bool) ? 1 : t == typeof(short) || t == typeof(ushort) || t == typeof(char) ? 2
            : t == typeof(int) || t == typeof(uint) || t == typeof(float) ? 4 : 8;
    }

    private static string CountByType(IEnumerable<Node> nodes) =>
        string.Join(", ", nodes.GroupBy(n => n.GetType().Name).OrderByDescending(g => g.Count()).Select(g => $"{g.Count()} {g.Key}"));

    /// <summary>Spürhilfe bei einem Leck: der Weg von einem statischen Feld oder einem losen Knoten zu den Gegenständen, die frei sein müssten.</summary>
    private void ShowHolders(object?[] targets)
    {
        var fields = new Dictionary<Type, FieldInfo[]>();
        var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
        var queue = new Queue<(object Thing, int From, string Via)>();
        var steps = new List<(string Name, int From)>();
        void Look(object? o, int from, string via)
        {
            if (o is null or string or MemberInfo or Assembly or Module or WeakReference || !o.GetType().IsValueType && !seen.Add(o)) return;
            queue.Enqueue((o, from, via));
        }
        void Begin(object? o, string name)
        {
            if (o is null) return;
            steps.Add((name, -1));
            Look(o, steps.Count - 1, "");
        }
        foreach (var node in LoneNodes()) Begin(node, "loser Knoten");
        foreach (var node in GetTree().Root.FindChildren("*", "", true, false))
            if (node is not Probe) Begin(node, $"Knoten {node.GetPath()}");
        foreach (var type in typeof(Main).Assembly.GetTypes().Concat(typeof(Selfcraft.Core.World.ChunkMap).Assembly.GetTypes()))
            if (!type.ContainsGenericParameters && !type.FullName!.Contains(nameof(Probe)))
                foreach (var f in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    if (!f.IsLiteral && !Plain(f.FieldType)) Begin(f.GetValue(null), $"statisch {type.Name}.{f.Name}");

        var watch = Stopwatch.StartNew();
        int found = 0;
        while (found < 4 && queue.Count > 0 && watch.Elapsed.TotalSeconds < 60)
        {
            var (o, from, via) = queue.Dequeue();
            var type = o.GetType();
            steps.Add(($"{via}: {type.Name}", from));
            int here = steps.Count - 1;
            if (targets.Any(t => ReferenceEquals(t, o)))
            {
                var way = new List<string>();
                for (int k = here; k >= 0; k = steps[k].From) way.Insert(0, steps[k].Name);
                Note("  gehalten von: " + string.Join(" → ", way));
                found++;
            }
            else if (o is Array array)
            {
                if (!Plain(type.GetElementType()!)) foreach (var e in array) Look(e, here, "[]");
            }
            else if (o is Delegate call)
                foreach (var one in call.GetInvocationList()) Look(one.Target, here, one.Method.Name);
            else
                foreach (var f in FieldsOf(type)) Look(f.GetValue(o), here, f.Name);
        }
        if (found == 0) Note($"  gehalten von: kein Weg gefunden (vielleicht eine laufende Aufgabe oder ein Signal), {seen.Count} Gegenstände in {watch.Elapsed.TotalSeconds:0.0} s{(queue.Count > 0 ? ", nicht alle" : "")}");

        FieldInfo[] FieldsOf(Type type)
        {
            if (fields.TryGetValue(type, out var known)) return known;
            var list = new List<FieldInfo>();
            for (var t = type; t is not null && t != typeof(object); t = t.BaseType)
                list.AddRange(t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly).Where(f => !Plain(f.FieldType)));
            return fields[type] = [.. list];
        }

        static bool Plain(Type t) => t.IsPrimitive || t.IsEnum || t.IsPointer || t.IsByRefLike || t == typeof(string) || t.Name.StartsWith("WeakReference");
    }
}
