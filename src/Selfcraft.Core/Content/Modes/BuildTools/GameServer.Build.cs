using Selfcraft.Core.Audio;
using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

// Bauwerkzeuge für ganze Bereiche (Vorbild: die Weltbearbeitung in Vintage Story). Erlaubt im Kreativmodus und Berechtigten; fremdes Land, Verstärktes
// und Händlerlager bleiben unberührt. Hier stehen Auswahl, Zwischenablage und was sich tun lässt; ausgeführt wird in GameServer.Build.Jobs.cs.
public sealed partial class GameServer
{
    /// <summary>Was ein Spieler gerade ausgewählt, kopiert und gebaut hat. Gilt, bis er geht.</summary>
    private sealed class BuildState
    {
        public BlockPos? First, Second;
        public Cutout? Clip;

        /// <summary>Woher die Zwischenablage stammt: die untere Nordwestecke.</summary>
        public BlockPos? ClipFrom;
        public int Stamp;
        public readonly List<BuildStep> Undo = [], Redo = [];
        public readonly BuildDataParts Upload = new();
        public readonly Queue<BuildDataMsg> Outbox = new();
        public bool Told; // weiß sein Spiel, dass er darf?

        /// <summary>Kam der letzte Auftrag als Befehl? Nur dann steht das Ergebnis im Chat; am Werkzeug und im Fenster sieht man es.</summary>
        public bool Tell;

        public BuildBox? Box => (First ?? Second) is { } a ? BuildBox.Of(a, Second ?? a) : null;
    }

    private readonly Dictionary<int, BuildState> _build = [];
    private int _buildStamp;

    private BuildState BuildOf(PlayerSession s) => _build.TryGetValue(s.Id, out var b) ? b : _build[s.Id] = new BuildState();

    /// <summary>Kreativmodus oder Serverrechte; Besucher und Zuschauer nie.</summary>
    private bool MayBuild(PlayerSession s) => !s.Dead && !Spectating(s) && (Creative(s) || s.IsAdmin) && !IsVisitor(s);

    private BuildJob? JobOf(PlayerSession s) => _buildJobs.Find(j => j.By == s && !j.Aside);

    /// <summary>Der Stand an sein Spiel. Wer nicht bauen darf und es nie durfte, bekommt nichts.</summary>
    private void SendBuild(PlayerSession s)
    {
        bool may = MayBuild(s);
        if (!may && !_build.ContainsKey(s.Id)) return;
        var b = BuildOf(s);
        var job = JobOf(s);
        if (may && !b.Told) _ = Task.Run(() => CreativeItems.Offers(0) | IsPlain(0)); // die Tabellen entstehen nebenher, nicht im ersten Auftrag
        b.Told = may;
        s.Conn.Send(new BuildStateMsg(may, b.First, b.Second, b.Clip is null ? 0 : b.Stamp, b.Undo.LastOrDefault()?.What ?? "", b.Redo.LastOrDefault()?.What ?? "",
            job is null ? -1 : (int)(job.Progress * 100), job?.What ?? ""));
    }

    internal void BuildLeft(int player)
    {
        if (!_build.Remove(player)) return;
        foreach (var job in _buildJobs) if (job.By.Id == player && job is not EditJob) job.Cancelled = true; // was schon schreibt, schreibt zu Ende
        _buildResend.Remove(player);
    }

    /// <summary>In jedem Takt: wer dazukam oder den Modus wechselte, und die Zwischenablagen, die noch unterwegs sind.</summary>
    private void TickBuildState()
    {
        foreach (var s in _players.Values)
            if (_build.TryGetValue(s.Id, out var b))
            {
                if (b.Told != MayBuild(s)) SendBuild(s);
                for (int i = 0; i < 2 && s.Conn.PendingSends <= 256 && b.Outbox.TryDequeue(out var part); i++) SendContent(s.Id, part);
            }
            else if (MayBuild(s)) SendBuild(s);
    }

    /// <summary>Darf er, und läuft nicht schon etwas? Sonst sagt es ihm, warum nicht.</summary>
    private string? CannotBuild(PlayerSession s) =>
        !MayBuild(s) ? "Die Bauwerkzeuge gibt es nur im Kreativmodus oder mit Serverrechten." : JobOf(s) is { } job ? $"Es läuft noch: {job.What}." : null;

    private void SetClip(PlayerSession s, Cutout clip, BlockPos? from)
    {
        var b = BuildOf(s);
        (b.Clip, b.ClipFrom, b.Stamp) = (clip, from, ++_buildStamp);
        b.Outbox.Clear();
        int stamp = b.Stamp;
        // Packen dauert bei einer Million Blöcke: im Hintergrund, verschickt wird im Takt
        _buildJobs.Add(new ThinkJob<List<BuildDataMsg>>(s, "Zwischenablage", () => [.. BuildDataMsg.Split(stamp, clip.ToBytes())], parts =>
        {
            if (b.Stamp == stamp) foreach (var part in parts) b.Outbox.Enqueue(part);
        }) { Aside = true });
        SendBuild(s);
    }

    /// <summary>Ein Auftrag, der etwas ändert, mit Schritt zum Zurücknehmen und einer Zeile im Chat (<paramref name="said"/> sonst keine).</summary>
    private void StartEdit(PlayerSession s, string what, IReadOnlyList<BuildBox> boxes, Func<BlockPos, ushort, Want> want, string? said = null, BuildBox? after = null)
    {
        var b = BuildOf(s);
        var before = b.Box;
        if (!b.Tell) said = null;
        _buildJobs.Add(new EditJob(s, what, boxes, want, job =>
        {
            FreePlayers(job);
            if (job.Changed > 0)
            {
                (job.Step.Before, job.Step.After) = after is null ? (null, null) : (before, after);
                Remember(b, job.Step);
                if (after is { } box) (b.First, b.Second) = (box.Min, box.Max);
                EmitSound(Sound.PlaceStone, s.Position, 0.6f, 0.8f, only: s);
            }
            if (said is not null || job.Refused > 0) SayDone(s, said ?? what, job);
        }));
        SendBuild(s);
    }

    private static void SayDone(PlayerSession s, string what, EditJob job)
    {
        string text = job.Cancelled ? $"{what}: abgebrochen nach {job.Changed:N0} Blöcken." : job.Changed == 0 && job.Refused == 0 ? $"{what}: Es gab nichts zu ändern." : $"{what}: {job.Changed:N0} Blöcke.";
        Reply(s, text);
        if (job.Refused > 0) Reply(s, $"{job.Refused:N0} Blöcke gehören jemandem oder sind geschützt und blieben stehen.");
    }

    private static void Remember(BuildState b, BuildStep step)
    {
        b.Redo.Clear();
        b.Undo.Add(step);
        while (b.Undo.Count > BuildRules.UndoSteps || b.Undo.Count > 1 && b.Undo.Sum(u => u.Cells) > BuildRules.UndoCells) b.Undo.RemoveAt(0);
    }

    // ---------------- Was sich tun lässt ----------------

    /// <summary>Ausführen, was das Spiel oder ein Befehl (<paramref name="tell"/>) will. Gibt zurück, was dagegen spricht, oder null.</summary>
    private string? Build(PlayerSession s, BuildMsg m, bool tell = false)
    {
        var b = BuildOf(s);
        b.Tell = tell;
        if (m.Act == BuildAct.Cancel)
        {
            if (JobOf(s) is not { } running) return "Es läuft nichts.";
            running.Cancelled = true;
            return null;
        }
        if (!MayBuild(s)) return CannotBuild(s);
        switch (m.Act)
        {
            case BuildAct.First or BuildAct.Second:
                if (!NearBuilder(s, m.At) || !WorldConstants.IsInsideHeight(m.At.Y)) return "Das ist zu weit weg.";
                bool one = m.Act == BuildAct.First;
                BlockPos? first = one ? m.At : b.First, second = one ? b.Second : m.At;
                // Eine neue Ecke weit weg von der alten beginnt eine neue Auswahl, statt zu schimpfen
                if (first is { } p && second is { } q && BuildRules.TooBig(BuildBox.Of(p, q)) is not null) (first, second) = (one ? m.At : null, one ? null : m.At);
                (b.First, b.Second) = (first, second);
                SendBuild(s);
                return null;
            case BuildAct.Deselect:
                (b.First, b.Second) = (null, null);
                SendBuild(s);
                return null;
            case BuildAct.Shift:
                if (b.Box is not { } old) return NoBox;
                if (Shifted(old, m.A, m.B) is not { } moved) return "Kleiner geht es nicht.";
                if (BuildRules.TooBig(moved) is { } big) return big;
                if (!WorldConstants.IsInsideHeight(moved.Min.Y) || !WorldConstants.IsInsideHeight(moved.Max.Y)) return "Dort endet die Welt.";
                (b.First, b.Second) = (moved.Min, moved.Max);
                SendBuild(s);
                return null;
            case BuildAct.SelectClip:
                if (b.Clip is not { } c || b.ClipFrom is not { } from) return NoClip;
                (b.First, b.Second) = (from, from.Offset(c.SizeX - 1, c.SizeY - 1, c.SizeZ - 1));
                SendBuild(s);
                return null;
        }
        if (CannotBuild(s) is { } no) return no;
        switch (m.Act)
        {
            case BuildAct.Undo or BuildAct.Redo:
                return GoBack(s, b, m.Act == BuildAct.Undo, tell);
            case BuildAct.Turn or BuildAct.Mirror:
                if (b.Clip is not { } clip) return NoClip;
                bool turn = m.Act == BuildAct.Turn;
                _buildJobs.Add(new ThinkJob<Cutout>(s, turn ? "Drehen" : "Spiegeln", () => turn ? clip.Turned(m.A) : clip.Mirrored(m.A == 1), done => SetClip(s, done, b.ClipFrom)));
                SendBuild(s);
                return null;
            case BuildAct.Paste:
                return Paste(s, b, m.At, m.A == 1);
            case BuildAct.Ball or BuildAct.Cylinder:
                return Round(s, m);
            case BuildAct.Brush:
                return Brush(s, m);
        }
        if (b.Box is not { } box) return NoBox;
        if (BuildRules.TooBig(box) is { } tooBig) return tooBig;
        switch (m.Act)
        {
            case BuildAct.Fill:
                if (!BuildRules.Fills(m.Block)) return NoFill(m.Block);
                var mask = (BuildMask)System.Math.Clamp(m.A, 0, (int)BuildMask.Blocks);
                StartEdit(s, "Füllen", [box], (_, was) => Hits(mask, was) ? new Want(true, m.Block) : Want.Keep, "Gefüllt");
                return null;
            case BuildAct.Empty:
                StartEdit(s, "Leeren", [box], (_, _) => new Want(true, BlockIds.Air), "Geleert");
                return null;
            case BuildAct.Replace:
                if (!BuildRules.Fills(m.Block)) return NoFill(m.Block);
                ushort old = BuildRules.ItemOf(m.Other);
                var swaps = new Dictionary<ushort, ushort?>();
                StartEdit(s, "Ersetzen", [box], (_, was) =>
                {
                    if (!swaps.TryGetValue(was, out var to)) swaps[was] = to = BuildRules.ItemOf(was) == old ? BuildRules.Swap(was, m.Block) : null;
                    return to is { } id ? new Want(true, id) : Want.Keep;
                }, "Ersetzt");
                return null;
            case BuildAct.Walls or BuildAct.Hull:
                if (!BuildRules.Fills(m.Block)) return NoFill(m.Block);
                bool hull = m.Act == BuildAct.Hull;
                StartEdit(s, hull ? "Hülle" : "Wände", [box], (p, _) =>
                    p.X == box.Min.X || p.X == box.Max.X || p.Z == box.Min.Z || p.Z == box.Max.Z || hull && (p.Y == box.Min.Y || p.Y == box.Max.Y)
                        ? new Want(true, m.Block) : Want.Keep, hull ? "Hülle gebaut" : "Wände gebaut");
                return null;
            case BuildAct.Copy or BuildAct.Cut:
                _buildJobs.Add(new CopyJob(s, "Kopieren", box, cut =>
                {
                    SetClip(s, cut, box.Min);
                    if (m.Act == BuildAct.Cut) StartEdit(s, "Ausschneiden", [box], (_, _) => new Want(true, BlockIds.Air), "Ausgeschnitten");
                    else if (tell) Reply(s, $"Kopiert: {cut.SizeX} × {cut.SizeY} × {cut.SizeZ}, {cut.Filled:N0} Blöcke.");
                }));
                SendBuild(s);
                return null;
            case BuildAct.Move:
                return Move(s, box, m.A, m.B);
            case BuildAct.Repeat:
                return Repeat(s, box, m.A, m.B);
        }
        return null;
    }

    private const string NoBox = "Setze erst zwei Ecken, mit dem Fluchtstab oder mit /bau 1 und /bau 2.";
    private const string NoClip = "Die Zwischenablage ist leer. Kopiere erst etwas oder lade eine Vorlage.";

    private static string NoFill(ushort block) => block != BlockIds.Air && BlockRegistry.Exists(block) ? $"{BlockRegistry.Get(block).Name}: Damit lässt sich kein Bereich füllen." : "Damit lässt sich kein Bereich füllen.";

    private static bool NearBuilder(PlayerSession s, BlockPos p) =>
        System.Math.Abs(p.X - s.Position.X) <= BuildRules.Reach && System.Math.Abs(p.Z - s.Position.Z) <= BuildRules.Reach;

    /// <summary>Eine Seite nach außen (positiv) oder innen; null, wenn nichts übrig bliebe.</summary>
    private static BuildBox? Shifted(BuildBox box, int face, int by)
    {
        by = System.Math.Clamp(by, -BuildRules.MaxSide, BuildRules.MaxSide);
        var (dx, dy, dz) = BuildRules.Dir(System.Math.Clamp(face, 0, 5));
        bool up = dx + dy + dz > 0;
        var now = up ? box with { Max = box.Max.Offset(dx * by, dy * by, dz * by) } : box with { Min = box.Min.Offset(dx * by, dy * by, dz * by) };
        return now.IsEmpty ? null : now;
    }

    private static bool Hits(BuildMask mask, ushort was) => mask switch
    {
        BuildMask.Air => was == BlockIds.Air || BlockRegistry.Get(was).Replaceable && !BlockRegistry.IsLiquid(was),
        BuildMask.Blocks => was != BlockIds.Air,
        _ => true,
    };

    private string? GoBack(PlayerSession s, BuildState b, bool back, bool tell)
    {
        var (from, to) = back ? (b.Undo, b.Redo) : (b.Redo, b.Undo);
        if (from.Count == 0) return back ? "Es gibt nichts zurückzunehmen." : "Es gibt nichts zu wiederholen.";
        var step = from[^1];
        _buildJobs.Add(new EditJob(s, step, back, job =>
        {
            FreePlayers(job);
            from.Remove(step); // erst jetzt: Ließ sich der Bereich nicht laden, geht es später noch einmal
            to.Add(step);
            if ((back ? step.Before : step.After) is { } box) (b.First, b.Second) = (box.Min, box.Max);
            if (tell || job.Refused > 0) SayDone(s, back ? "Zurückgenommen" : "Wiederholt", job);
        }));
        SendBuild(s);
        return null;
    }

    private string? Paste(PlayerSession s, BuildState b, BlockPos at, bool air)
    {
        if (b.Clip is not { } clip) return NoClip;
        if (!NearBuilder(s, at)) return "Das ist zu weit weg.";
        var box = BuildBox.At(at, clip.SizeX, clip.SizeY, clip.SizeZ);
        if (box.Max.Y < 0 || box.Min.Y >= WorldConstants.WorldHeight) return "Dort endet die Welt.";
        StartEdit(s, "Einfügen", [box], (p, _) => From(clip, p.X - at.X, p.Y - at.Y, p.Z - at.Z, air), "Eingefügt", box);
        return null;
    }

    private static Want From(Cutout clip, int x, int y, int z, bool air = true) =>
        clip.At(x, y, z) is var id && (air || id != BlockIds.Air) ? new Want(true, id, clip.MoreAt(x, y, z)) : Want.Keep;

    private string? Move(PlayerSession s, BuildBox box, int face, int by)
    {
        by = System.Math.Clamp(by, 1, BuildRules.MaxSide);
        var (dx, dy, dz) = BuildRules.Dir(System.Math.Clamp(face, 0, 5));
        var to = box.Shifted(dx * by, dy * by, dz * by);
        if (!WorldConstants.IsInsideHeight(to.Min.Y) || !WorldConstants.IsInsideHeight(to.Max.Y)) return "Dort endet die Welt.";
        _buildJobs.Add(new CopyJob(s, "Verschieben", box, cut => StartEdit(s, "Verschieben", [to, box], (p, _) =>
            to.Contains(p) ? From(cut, p.X - to.Min.X, p.Y - to.Min.Y, p.Z - to.Min.Z) : new Want(true, BlockIds.Air), "Verschoben", to)));
        SendBuild(s);
        return null;
    }

    private string? Repeat(PlayerSession s, BuildBox box, int face, int count)
    {
        count = System.Math.Clamp(count, 1, BuildRules.MaxRepeat);
        if (box.Volume * count > BuildRules.MaxCells) return $"Das wären {box.Volume * count:N0} Blöcke, höchstens {BuildRules.MaxCells:N0}.";
        var (dx, dy, dz) = BuildRules.Dir(System.Math.Clamp(face, 0, 5));
        var all = Enumerable.Range(1, count).Select(i => box.Shifted(dx * i * box.SizeX, dy * i * box.SizeY, dz * i * box.SizeZ))
            .Where(c => WorldConstants.IsInsideHeight(c.Min.Y) && WorldConstants.IsInsideHeight(c.Max.Y)).ToList();
        if (all.Count == 0) return "Dort endet die Welt.";
        _buildJobs.Add(new CopyJob(s, "Aneinanderreihen", box, cut => StartEdit(s, "Aneinanderreihen", all, (p, _) =>
            From(cut, Wrapped(p.X - box.Min.X, cut.SizeX), Wrapped(p.Y - box.Min.Y, cut.SizeY), Wrapped(p.Z - box.Min.Z, cut.SizeZ)), "Aneinandergereiht")));
        SendBuild(s);
        return null;

        static int Wrapped(int at, int size) => (at % size + size) % size;
    }

    private string? Round(PlayerSession s, BuildMsg m)
    {
        if (!BuildRules.Fills(m.Block)) return NoFill(m.Block);
        if (!NearBuilder(s, m.At)) return "Das ist zu weit weg.";
        int r = System.Math.Clamp(m.A, 0, BuildRules.MaxRadius);
        var c = m.At;
        if (m.Act == BuildAct.Ball)
        {
            bool hollow = m.B == 1;
            StartEdit(s, "Kugel", [BuildBox.At(c.Offset(-r, -r, -r), 2 * r + 1, 2 * r + 1, 2 * r + 1)], (p, _) =>
            {
                int dx = p.X - c.X, dy = p.Y - c.Y, dz = p.Z - c.Z;
                return BuildRules.InBall(dx, dy, dz, r) && !(hollow && BuildRules.InBall(dx, dy, dz, r - 1)) ? new Want(true, m.Block) : Want.Keep;
            }, "Kugel gebaut");
            return null;
        }
        int height = System.Math.Clamp(System.Math.Abs(m.B), 1, BuildRules.MaxSide);
        var box = BuildBox.At(c.Offset(-r, 0, -r), 2 * r + 1, height, 2 * r + 1);
        if (BuildRules.TooBig(box) is { } big) return big;
        StartEdit(s, "Zylinder", [box], (p, _) =>
            BuildRules.InDisc(p.X - c.X, p.Z - c.Z, r) && !(m.B < 0 && BuildRules.InDisc(p.X - c.X, p.Z - c.Z, r - 1)) ? new Want(true, m.Block) : Want.Keep, "Zylinder gebaut");
        return null;
    }

    // ---------------- Gelände ----------------

    /// <summary>So weit über und unter der angeklickten Stelle sucht der Pinsel den Boden.</summary>
    private const int BrushDepth = 24;

    private string? Brush(PlayerSession s, BuildMsg m)
    {
        if (!NearBuilder(s, m.At)) return "Das ist zu weit weg.";
        var kind = (BrushKind)System.Math.Clamp(m.A >> 8, 0, (int)BrushKind.Cover);
        int r = System.Math.Clamp(m.A & 255, 0, BuildRules.MaxBrush), strength = System.Math.Clamp(m.B, 1, BuildRules.MaxStrength);
        if (kind == BrushKind.Cover && !BuildRules.Fills(m.Block)) return NoFill(m.Block);
        var plan = BrushPlan(m.At, r, kind, strength, m.Block);
        if (plan.Count == 0) return null;
        var box = plan.Keys.Aggregate(new BuildBox(m.At, m.At), (b, p) => BuildBox.Of(
            new(System.Math.Min(b.Min.X, p.X), System.Math.Min(b.Min.Y, p.Y), System.Math.Min(b.Min.Z, p.Z)), new(System.Math.Max(b.Max.X, p.X), System.Math.Max(b.Max.Y, p.Y), System.Math.Max(b.Max.Z, p.Z))));
        StartEdit(s, kind switch { BrushKind.Raise => "Anheben", BrushKind.Lower => "Absenken", BrushKind.Smooth => "Glätten", _ => "Bedecken" },
            [box], (p, _) => plan.TryGetValue(p, out ushort id) ? new Want(true, id) : Want.Keep);
        return null;
    }

    /// <summary>Gewachsener Boden, den der Pinsel formt: volle Blöcke, aber keine Bäume.</summary>
    private static bool IsGround(ushort id) => id != BlockIds.Air && BlockRegistry.Get(id) is { Render: RenderKind.Opaque, Solid: true } && !Trees.IsLog(id) && !Trees.IsLeaves(id) && IsPlain(id);

    private int? GroundAt(int x, int z, int near)
    {
        int top = System.Math.Min(WorldConstants.WorldHeight - 1, near + BrushDepth);
        if (!_world.IsLoaded(x, System.Math.Max(0, near), z)) return null;
        for (int y = top; y >= System.Math.Max(1, near - BrushDepth); y--)
            if (IsGround(_world.GetBlock(x, y, z))) return y == top ? null : y;
        return null;
    }

    /// <summary>Welche Blöcke der Pinsel setzt. Er arbeitet je Säule; zum Rand hin wird er schwächer, damit keine Stufe stehen bleibt.</summary>
    private Dictionary<BlockPos, ushort> BrushPlan(BlockPos at, int r, BrushKind kind, int strength, ushort cover)
    {
        var plan = new Dictionary<BlockPos, ushort>();
        int around = kind == BrushKind.Smooth ? 2 : 0, side = 2 * (r + around) + 1;
        var ground = new int?[side * side];
        for (int dz = -r - around; dz <= r + around; dz++)
        for (int dx = -r - around; dx <= r + around; dx++)
            ground[(dz + r + around) * side + dx + r + around] = GroundAt(at.X + dx, at.Z + dz, at.Y);
        int? Ground(int dx, int dz) => ground[(dz + r + around) * side + dx + r + around];

        for (int dz = -r; dz <= r; dz++)
        for (int dx = -r; dx <= r; dx++)
        {
            if (!BuildRules.InDisc(dx, dz, r) || Ground(dx, dz) is not { } h) continue;
            int x = at.X + dx, z = at.Z + dz;
            double share = 0.5 * (1 + System.Math.Cos(System.Math.PI * System.Math.Min(1, System.Math.Sqrt(dx * dx + dz * dz) / (r + 1))));
            if (kind == BrushKind.Cover)
            {
                for (int y = h; y > System.Math.Max(0, h - strength); y--) plan[new(x, y, z)] = cover;
                continue;
            }
            int by = kind == BrushKind.Raise ? (int)System.Math.Round(strength * share) : -(int)System.Math.Round(strength * share);
            if (kind == BrushKind.Smooth)
            {
                double sum = 0, weight = 0;
                for (int oz = -2; oz <= 2; oz++)
                for (int ox = -2; ox <= 2; ox++)
                    if (Ground(dx + ox, dz + oz) is { } other)
                    {
                        double w = 1.0 / (1 + ox * ox + oz * oz);
                        (sum, weight) = (sum + other * w, weight + w);
                    }
                by = System.Math.Clamp((int)System.Math.Round(sum / weight) - h, -strength, strength);
            }
            by = System.Math.Clamp(h + by, 1, WorldConstants.WorldHeight - 2) - h;
            if (by != 0) Lift(plan, x, z, h, by);
        }
        return plan;
    }

    /// <summary>Hebt oder senkt eine Säule: Oben liegt danach derselbe Block wie zuvor, darunter füllt, was unter ihm lag; ein Halm obenauf geht mit.</summary>
    private void Lift(Dictionary<BlockPos, ushort> plan, int x, int z, int h, int by)
    {
        ushort top = _world.GetBlock(x, h, z), under = _world.GetBlock(x, h - 1, z);
        if (!IsGround(under)) under = top;
        ushort plant = _world.GetBlock(x, h + 1, z);
        bool carry = plant != BlockIds.Air && BlockRegistry.Get(plant) is { NeedsSupport: true } && BlockRegistry.Get(_world.GetBlock(x, h + 2, z)) is not { NeedsSupport: true };
        int now = h + by;
        if (by > 0)
        {
            for (int y = h + 1; y <= now; y++) // gegen eine Decke hebt er nicht
                if (_world.GetBlock(x, y, z) is var there && there != BlockIds.Air && !BlockRegistry.Get(there).Replaceable) { now = y - 1; break; }
            if (now == h) return;
            for (int y = h; y < now; y++) plan[new(x, y, z)] = under;
            plan[new(x, now, z)] = top;
        }
        else
        {
            for (int y = h; y > now; y--) plan[new(x, y, z)] = BlockIds.Air;
            if (_world.GetBlock(x, now, z) == under) plan[new(x, now, z)] = top; // der Rasen wandert mit hinunter, Fels bleibt Fels
            if (carry) plan[new(x, h + 1, z)] = BlockIds.Air;
        }
        if (carry && (by < 0 || _world.GetBlock(x, now + 1, z) is var above && (above == BlockIds.Air || now == h))) plan[new(x, now + 1, z)] = plant;
    }

    // ---------------- Nachrichten ----------------

    private void ReceiveBuild(PlayerSession s, ContentMsg msg)
    {
        if (msg is BuildMsg m)
        {
            if (Build(s, m) is { } no) Reply(s, no);
        }
        else if (msg is BuildDataMsg part) ReceiveTemplate(s, part);
    }

    /// <summary>Eine Vorlage aus dem Ordner des Spielers. Gelesen und geprüft wird im Hintergrund, und zwar alles (<see cref="Cutout.FromBytes"/>).</summary>
    private void ReceiveTemplate(PlayerSession s, BuildDataMsg part)
    {
        if (!MayBuild(s) || part.Parts > BuildDataMsg.MaxParts) return;
        var b = BuildOf(s);
        if (b.Upload.Add(part) is not { } data) return;
        if (CannotBuild(s) is { } no)
        {
            Reply(s, no);
            return;
        }
        _buildJobs.Add(new ThinkJob<Cutout>(s, "Vorlage laden", () => Cutout.FromBytes(data), clip =>
        {
            SetClip(s, clip, null);
        }));
        SendBuild(s);
    }
}
