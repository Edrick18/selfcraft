using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Göpel (<see cref="Draft"/>): aufstellen, anspannen, im Kreis gehen, fressen. Welches Tier an welchem Göpel zieht, weiß das Tier selbst
/// (<c>Work</c> und <c>WorksAt</c>, beides gespeichert); was der Göpel daraus macht, steht zweimal je Sekunde neu in seiner Blockkennung, und aus der
/// rechnen Server und Spiel die Kraft.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>So lange (Sekunden) läuft es nach dem letzten Bedarf weiter: Eine Mühle zwischen zwei Körnern lässt das Tier nicht jedes Mal anhalten.</summary>
    private const double GinLinger = 3;

    /// <summary>So lange (Sekunden) versucht ein angespanntes Tier, zum Laufkreis zu kommen, ohne ihm näher zu kommen; dann ist es wieder los.</summary>
    private const double GinPatience = 8;

    /// <summary>So lange (Sekunden) wartet es, wenn es unterwegs doch festsitzt, bis zum nächsten Versuch.</summary>
    private const double GinWait = 3;

    /// <summary>Ein Göpel mit angespanntem Tier. Steht nirgends gespeichert: Nach dem Laden meldet sich das Tier von selbst wieder an.</summary>
    private sealed class GinRun
    {
        public required int Animal { get; set; }

        /// <summary>Wer angespannt hat; er erfährt, wenn das Tier nicht an den Zugbaum kommt.</summary>
        public int By { get; set; }

        /// <summary>Geht es schon auf dem Laufkreis, und bei welchem Winkel ist es?</summary>
        public bool OnRing { get; set; }
        public double Angle { get; set; }

        /// <summary>Tempo des Zugbaums (Bogenmaß je Sekunde, das Vorzeichen ist die Richtung): wohin es will und was es gerade geht.</summary>
        public double Want { get; set; }
        public double Turn { get; set; }

        /// <summary>In diese Richtung geht es (1 rechtsherum), auch im Stehen schaut es dorthin.</summary>
        public int Sense { get; set; } = 1;

        /// <summary>Unterwegs zum Laufkreis: der kleinste Abstand bisher und wie lange er schon gilt. Auf dem Kreis: wie lange es festsitzt.</summary>
        public double Nearest { get; set; } = double.PositiveInfinity;
        public double Stalled { get; set; }

        /// <summary>Vor diesem Zeitpunkt (Sekunden seit Serverstart) geht es nicht weiter.</summary>
        public double WaitUntil { get; set; }

        /// <summary>Bis dahin gilt, dass im Netz etwas Kraft braucht.</summary>
        public double WantedUntil { get; set; }
    }

    private readonly Dictionary<BlockPos, GinRun> _ginRuns = new();

    /// <summary>Was die Kraftrechnung zuletzt über jeden Göpel wusste: ob sein Netz Kraft braucht, ob eine Bremse zieht, Tempo und Drehsinn der Welle.</summary>
    private readonly Dictionary<BlockPos, (bool Wanted, bool Braked, float Shaft, int Sense)> _ginNotes = new();

    private double GinClock => _tickCount * Dt;

    // ---------------- Aufstellen und Abbauen ----------------

    private bool PlaceGin(BlockPos pos, ushort item, ref ushort? id, ref string refusal)
    {
        if (!Draft.IsGin(item)) return false;
        string name = BlockRegistry.Get(BlockIds.Gin).Name;
        var top = pos.Offset(0, 1, 0);
        if (!WorldConstants.IsInsideHeight(top.Y) || !_world.HasChunk(top.Chunk) || !BlockRegistry.Get(_world.GetBlock(top)).Replaceable
            || _players.Values.Any(p => !Spectating(p) && PlayerBody.Intersects(p.Position, top)))
        {
            refusal = $"Der {name} braucht zwei freie Blöcke übereinander.";
            id = null;
        }
        else if (Draft.GinTooClose(_world, pos))
        {
            refusal = $"Hier läuft schon ein Tier an einem anderen {name}: Jeder braucht {Draft.GinSize} × {Draft.GinSize} Blöcke für sich.";
            id = null;
        }
        else id = BlockIds.Gin;
        return true;
    }

    private void GinPlaced(BlockPos pos, ushort id)
    {
        if (!Draft.IsGinFoot(id)) return;
        var top = pos.Offset(0, 1, 0);
        _world.SetByPlayer(top, BlockIds.GinTop);
        BroadcastBlock(top, BlockIds.GinTop);
    }

    /// <summary>Eine Hälfte ist weg: Die andere geht mit (ohne eigenen Fund), und das Tier ist los.</summary>
    private void GinRemoved(BlockPos pos, ushort removed)
    {
        if (!Draft.IsGin(removed)) return;
        bool wasTop = Draft.IsGinTop(removed);
        var other = pos.Offset(0, wasTop ? -1 : 1, 0);
        ushort id = _world.GetBlock(other);
        if (Draft.IsGin(id) && Draft.IsGinTop(id) != wasTop)
        {
            _world.SetByPlayer(other, BlockIds.Air);
            BroadcastBlock(other, BlockIds.Air);
        }
        if (GinAnimal(Draft.GinFoot(pos, removed)) is { } e) Unhitch(e, null);
    }

    // ---------------- Anspannen und Abspannen ----------------

    /// <summary>Das Tier, das an diesem Göpel zieht.</summary>
    private ServerEntity? GinAnimal(BlockPos foot) => _ginRuns.TryGetValue(foot, out var run) && _entities.Get(run.Animal) is { } e && PullsAt(e, foot) ? e : null;

    private static bool PullsAt(ServerEntity e, BlockPos foot) => e is { Removed: false, Harnessed: true, Work: DraftWork.Gin } && e.WorksAt == foot;

    /// <summary>Rechtsklick auf den Göpel: das Tier am Seil anspannen, oder das angespannte wieder ans Seil nehmen.</summary>
    private bool UseGin(PlayerSession s, BlockPos pos, ushort id)
    {
        if (!Draft.IsGin(id)) return false;
        var foot = Draft.GinFoot(pos, id);
        void Say(string text) => s.Conn.Send(new ChatMsg(ChatKind.Reply, text));
        if (GinAnimal(foot) is { } busy) Unhitch(busy, s);
        else if (LedAnimal(s) is not { } e) Say("Führ ein Tier im Halfter an den Göpel, dann spannst du es hier an.");
        else if (GearText(e) is { } pulls) Say(pulls); // Pflug oder Karren (GameServer.Draft.Plow.cs)
        else if (Draft.GinObstruction(_world, foot) is { } trouble)
            Say($"Das Tier braucht rings um die Säule {Draft.GinSize} × {Draft.GinSize} Blöcke ebenen, freien Boden: {Draft.GinTrouble(trouble)}.");
        else Hitch(e, foot, s);
        return true;
    }

    /// <summary>Spannt ein Tier an. Der Führstrick kommt ab, es geht von selbst zum Laufkreis.</summary>
    private void Hitch(ServerEntity e, BlockPos foot, PlayerSession? by)
    {
        (e.Work, e.WorksAt) = (DraftWork.Gin, foot);
        _ginRuns[foot] = new GinRun { Animal = e.Id, By = by?.Id ?? 0 };
        Lead(e, null);
    }

    /// <summary>Spannt ein Tier ab; mit <paramref name="to"/> hängt es gleich wieder am Seil dieses Spielers, sonst steht es frei im Halfter.</summary>
    private void Unhitch(ServerEntity e, PlayerSession? to)
    {
        if (e.WorksAt is { } foot && _ginRuns.TryGetValue(foot, out var run) && run.Animal == e.Id)
        {
            _ginRuns.Remove(foot);
            ShowGin(foot, GinState.Empty);
        }
        (e.Work, e.WorksAt) = (DraftWork.None, null);
        Lead(e, to);
    }

    /// <summary>Rechtsklick auf ein Tier am Zugbaum mit leerer Hand oder Halfter: abspannen. Umschalt nimmt wie sonst gleich das Halfter ab.</summary>
    partial void DraftGinUse(PlayerSession s, ServerEntity e, bool shift, ref bool done)
    {
        if (e.Work != DraftWork.Gin || shift || s.Inventory.SelectedStack.Id is not (0 or ItemIds.Halter)) return;
        Unhitch(e, s);
        done = true;
    }

    // ---------------- Der Göpel ----------------

    /// <summary>
    /// Beim Rechnen der Kraft: Was weiß dieses Netz über seine Göpel? Kraft fehlt, wenn etwas arbeiten will und die anderen Quellen dafür nicht
    /// reichen. Motoren zählen dabei nicht mit, sie springen erst ein, wenn die Tiere nicht genügen; ein Dynamo nimmt alles, was übrig ist.
    /// </summary>
    private void NoteGins(IReadOnlyList<BlockPos> nodes, bool braked)
    {
        if (!nodes.Any(p => Draft.IsGinFoot(_world.GetBlock(p)))) return;
        double others = 0, need = 0;
        bool dynamo = false;
        foreach (var p in nodes)
        {
            ushort id = _world.GetBlock(p);
            if (Draft.IsGin(id)) continue;
            var part = Electrics.PartOf(id);
            dynamo |= part == ElectricPart.Dynamo;
            if (Mechanics.IsSource(id)) others += part == ElectricPart.Motor ? 0 : SourcePower(p, id);
            else if (WantsPower(p, id)) need += Mechanics.Demand(id) * GearingAt(p);
        }
        var turning = PowerNet.Turning(_world, nodes);
        WaterWheels.FollowStream(_world, nodes, turning);
        Draft.FollowGins(_world, nodes, turning);
        foreach (var p in nodes)
            if (Draft.IsGinFoot(_world.GetBlock(p)))
                _ginNotes[p] = (dynamo || need > others, braked, _spin.GetValueOrDefault(p), turning.GetValueOrDefault(p, 1));
    }

    /// <summary>Nach jeder Kraftrechnung: Was macht jeder Göpel jetzt, und wie schnell geht sein Tier?</summary>
    private void TickGins()
    {
        if (_ginNotes.Count == 0) return;
        foreach (var (foot, note) in _ginNotes.ToList())
        {
            if (!Loaded(foot) || !Draft.IsGinFoot(_world.GetBlock(foot))) continue;
            if (!_ginRuns.ContainsKey(foot) && _entities.All.FirstOrDefault(a => PullsAt(a, foot)) is { } back)
                _ginRuns[foot] = new GinRun { Animal = back.Id }; // nach dem Laden
            if (GinAnimal(foot) is not { Def: { } def, Brain: { } b } e)
            {
                _ginRuns.Remove(foot);
                ShowGin(foot, GinState.Empty);
                continue;
            }
            var run = _ginRuns[foot];
            if (note.Wanted) run.WantedUntil = GinClock + GinLinger;
            var state = note.Braked ? GinState.Braked
                : b.Portions <= 0 && !GinFeeds(e, foot) ? GinState.Hungry
                : !run.OnRing || b.Sleep > 0 || GinClock < run.WaitUntil || GinClock >= run.WantedUntil || Draft.GinObstruction(_world, foot) is not null ? GinState.Rests
                : GinState.Pulls;
            float shaft = ShowGin(foot, state, Draft.Strength(def.Kind, b.Variant))
                ? PowerNet.Speeds(_world, PowerNet.Network(_world, foot, [], MaxMachineNet))[foot] : note.Shaft; // gleich, nicht erst bei der nächsten Rechnung
            run.Sense = note.Sense;
            run.Want = state == GinState.Pulls ? note.Sense * Draft.GinTurn(shaft) : 0;
        }
        _ginNotes.Clear();
    }

    /// <summary>Stellt den Block auf diesen Zustand; wahr, wenn er sich dadurch ändert.</summary>
    private bool ShowGin(BlockPos foot, GinState state, int force = 0)
    {
        ushort id = Draft.GinBlock(state, force);
        if (!Loaded(foot) || _world.GetBlock(foot) is var now && (now == id || !Draft.IsGinFoot(now))) return false;
        _world.SetByPlayer(foot, id);
        BroadcastBlock(foot, id);
        return true;
    }

    // ---------------- Das Tier ----------------

    /// <summary>Ein Takt eines angespannten Tiers: zum Laufkreis, dann Schritt für Schritt darauf entlang.</summary>
    partial void DraftGinStep(ServerEntity e, CreatureDef def, CreatureBrain b, ref bool done)
    {
        if (e.Work != DraftWork.Gin) return;
        if (e.WorksAt is not { } foot) { Unhitch(e, null); return; }
        if (!Loaded(foot))
        {
            Move(e, b, 0, 0, 0); // der Göpel steht im nächsten, noch nicht geladenen Chunk
            done = true;
            return;
        }
        if (!Draft.IsGinFoot(_world.GetBlock(foot))) { Unhitch(e, null); return; }
        if (!_ginRuns.TryGetValue(foot, out var run)) _ginRuns[foot] = run = new GinRun { Animal = e.Id }; // nach dem Laden
        if (run.Animal != e.Id)
        {
            if (GinAnimal(foot) is not null) { Unhitch(e, null); return; } // hier zieht schon eines
            _ginRuns[foot] = run = new GinRun { Animal = e.Id };
        }
        done = true;
        b.WanderTarget = null;
        if (b.Portions <= Livestock.Of(def.Kind)!.PortionsToMultiply - 1 && (_tickCount + e.Id) % 10 == 0) GinEat(e, def, b, foot);
        if (run.OnRing) WalkGin(e, def, b, foot, run);
        else JoinGin(e, def, b, foot, run);
    }

    /// <summary>Auf dem nächsten Weg zum Laufkreis. Kommt es dort nicht hin, ist es wieder los.</summary>
    private void JoinGin(ServerEntity e, CreatureDef def, CreatureBrain b, BlockPos foot, GinRun run)
    {
        var (angle, radius) = Draft.GinPolar(foot, e.Body.Position);
        double off = System.Math.Abs(radius - Draft.GinRadius);
        if (off < 0.12 && System.Math.Abs(e.Body.Position.Y - foot.Y) < 0.6)
        {
            (run.OnRing, run.Angle, run.Turn, run.Stalled) = (true, angle, 0, 0);
            return;
        }
        if (off < run.Nearest - 0.1) (run.Nearest, run.Stalled) = (off, 0);
        else if ((run.Stalled += Dt) > GinPatience)
        {
            if (_players.TryGetValue(run.By, out var by)) by.Conn.Send(new ChatMsg(ChatKind.Reply, $"{Livestock.Name(def.Kind, b.Variant)}: kommt nicht an den Zugbaum heran."));
            Unhitch(e, null);
            return;
        }
        WalkTo(e, b, Draft.GinSpot(foot, angle), 0.05, 0.4, def.WalkSpeed);
    }

    /// <summary>
    /// Ein Schritt auf dem Laufkreis: Der Winkel läuft weiter, und das Tier geht genau an die Stelle, die dazu gehört. Bleibt es dahinter zurück,
    /// weil doch etwas im Weg ist, zählt, wo es wirklich steht.
    /// </summary>
    private void WalkGin(ServerEntity e, CreatureDef def, CreatureBrain b, BlockPos foot, GinRun run)
    {
        double faster = Draft.GinPace / Draft.GinRadius * Dt / 0.4; // in 0,4 s von null auf volles Tempo
        run.Turn += System.Math.Clamp(run.Want - run.Turn, -faster, faster);
        run.Angle = System.Math.IEEERemainder(run.Angle + run.Turn * Dt, System.Math.Tau);
        var at = e.Body.Position;
        var next = Draft.GinSpot(foot, run.Angle);
        double dx = next.X - at.X, dz = next.Z - at.Z, dist = System.Math.Sqrt(dx * dx + dz * dz);
        int ahead = run.Turn != 0 ? System.Math.Sign(run.Turn) : run.Sense;
        e.Yaw = (float)System.Math.Atan2(System.Math.Sin(run.Angle) * ahead, -System.Math.Cos(run.Angle) * ahead);
        if (run.Turn != 0) b.Portions = System.Math.Max(0, b.Portions - Draft.GinAppetite * Dt * _calendar.DaysPerSecond * _worked * 24);
        double speed = System.Math.Min(dist / Dt, def.WalkSpeed * 1.5);
        e.Body.Tethered = true; // die Welle des Göpels läuft oft quer über den Laufkreis
        e.Body.Step(_world, dist > 1e-6 ? dx / dist : 0, dist > 1e-6 ? dz / dist : 0, speed, false, Dt, 1 / Dt);
        e.Body.Tethered = false;

        var (angle, radius) = Draft.GinPolar(foot, e.Body.Position);
        if (System.Math.Abs(radius - Draft.GinRadius) > 1 || System.Math.Abs(e.Body.Position.Y - foot.Y) > 1)
        {
            (run.OnRing, run.Nearest, run.Stalled) = (false, double.PositiveInfinity, 0); // fortgeschwemmt, versetzt oder heruntergefallen
            return;
        }
        if (HorizontalDistance(e.Body.Position, next) < 0.3) { run.Stalled = 0; return; }
        run.Angle = angle;
        if ((run.Stalled += Dt) < 1) return;
        (run.Stalled, run.Turn, run.Want) = (0, 0, 0);
        run.WaitUntil = GinClock + GinWait;
    }

    // ---------------- Futter ----------------

    private bool GinEats(CreatureDef def, BlockContainer c) => c.Slots[0].Count > 0 && Livestock.Eats(def.Kind, c.Slots[0].Id);

    /// <summary>Kommt das Tier auf seinem Kreis an Futter vorbei?</summary>
    private bool GinFeeds(ServerEntity e, BlockPos foot) =>
        NearestContainer(ContainerKind.Trough, foot.Center, Draft.GinRadius + Draft.GinFeedReach + 1, c => Draft.GinPasses(foot, c.Pos.Center) && GinEats(e.Def!, c)) is not null
        || _entities.All.Any(o => o is { Removed: false, Kind: EntityKind.Item } && Livestock.Eats(e.Kind, o.Item.Id) && System.Math.Abs(o.Body.Position.Y - foot.Y) < 1
                                  && System.Math.Abs(Draft.GinPolar(foot, o.Body.Position).Radius - Draft.GinRadius) < 1);

    /// <summary>
    /// Arbeit macht Hunger: Was es im Vorbeigehen aus einem Trog erreicht, nimmt es sich, sobald eine Portion Platz hat. Loses Futter frisst es wie
    /// jedes andere Tier (<c>TickLivestock</c>).
    /// </summary>
    private void GinEat(ServerEntity e, CreatureDef def, CreatureBrain b, BlockPos foot)
    {
        var at = e.Body.Position;
        if (NearestContainer(ContainerKind.Trough, at, Draft.GinFeedReach + 1, c => HorizontalDistance(c.Pos.Center, at) < Draft.GinFeedReach
                && Draft.GinPasses(foot, c.Pos.Center) && GinEats(def, c)) is not { } trough)
        {
            if (b.Portions <= 0) b.EatAt = System.Math.Min(b.EatAt, GameHours); // hungrig nimmt es auch, was vor ihm am Boden liegt
            return;
        }
        trough.Slots[0] = trough.Slots[0].WithCount(trough.Slots[0].Count - 1);
        UpdateViewers(trough);
        AteLivestock(b, Livestock.Of(def.Kind)!, GameHours);
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Spannt ein Tier ohne Klick an: Es bekommt das Halfter und geht von selbst zum Laufkreis.</summary>
    public void HitchForTest(int entityId, BlockPos foot) => RunOnTick(() =>
    {
        if (_entities.Get(entityId) is not { Brain: { } b } e) return;
        (b.Tame, e.Harnessed) = (true, true);
        Hitch(e, foot, null);
    });

    /// <summary>
    /// Wie es um den Göpel steht: Zustand, angespanntes Tier, ob es auf dem Laufkreis geht, Tempo des Zugbaums und Drehzahl der Welle (Bogenmaß je
    /// Sekunde, mit Drehsinn).
    /// </summary>
    public (GinState State, int Animal, bool OnRing, double Turn, float Shaft)? GinForTest(BlockPos foot)
    {
        (GinState, int, bool, double, float)? result = null;
        RunOnTick(() =>
        {
            if (!Draft.IsGinFoot(_world.GetBlock(foot))) return;
            var run = _ginRuns.GetValueOrDefault(foot);
            result = (Draft.GinStateOf(_world.GetBlock(foot)), GinAnimal(foot)?.Id ?? 0, run?.OnRing ?? false, run?.Turn ?? 0, _spin.GetValueOrDefault(foot));
        });
        return result;
    }
}
